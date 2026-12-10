using ZellburyQueueSim.Engine;
using ZellburyQueueSim.Models;
using ZellburyQueueSim.Queueing;

namespace ZellburyQueueSim.Services;

/// <summary>
/// `dotnet run -- --selftest` : checks the lookup-table generation logic and core engine/calculators.
/// </summary>
public static class SelfTest
{
    private static int _fail, _pass;
    private static void Check(string name, double actual, double expected, double tol = 0.01)
    {
        bool ok = Math.Abs(actual - expected) <= tol;
        if (ok) _pass++; else _fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}: got {actual:0.####}, expected {expected:0.####}");
    }

    private static List<Customer> Jobs(double[] arr, double[] svc, int[] pri) =>
        arr.Select((a, i) => new Customer { Id = i + 1, ArrivalTime = a, ServiceTime = svc[i], Priority = pri[i],
                                            InterArrivalTime = i == 0 ? 0 : a - arr[i - 1] }).ToList();

    public static int Run()
    {
        // Simple random function: U strictly inside (0,1]
        var g = new SimpleRandom(1);
        bool uOk = true; for (int i = 0; i < 100000; i++) { double u = g.NextUniform(); if (!(u > 0 && u <= 1)) uOk = false; }
        Check("SimpleRandom U always in (0,1]", uOk ? 1 : 0, 1, 0);

        // Empirical inverse transform, course example (data 2.76,1.83,0.80,1.45,1.24 ; R = 0.71)
        Check("Empirical inverse transform R=0.71", SimpleRandom.EmpiricalInverse(new[] { 0.80, 1.24, 1.45, 1.83, 2.76 }, 0.71), 1.659, 0.001);

        // Calculators
        Check("M/M/1 rho=0.8 Lq", MMcModel.Compute(0.8, 1, 1).Lq, 3.2);
        var mmc = MMcModel.Compute(2.0 / 15, 1.0 / 15, 3);
        Check("M/M/3 (a=2) P0", mmc.P0!.Value, 0.1111, 0.0005);
        Check("M/M/3 (a=2) Lq", mmc.Lq, 0.8889, 0.0005);
        var mg3 = MGcModel.Compute(1.0 / 5, 1.0 / 12, 3, 9);
        Check("M/G/3 Lq", mg3.Lq, 1.375, 0.001);
        Check("M/G/3 W", mg3.W, 18.875, 0.005);
        double ca2 = 40 / (7.5 * 7.5), cs2 = (100.0 / 12) / (15 * 15);
        Check("G/G/3 Lq", GGcModel.Compute(1 / 7.5, 1.0 / 15, 3, ca2, cs2).Lq, 0.33, 0.005);

        // Variability used by each model
        var vMM = MMcModel.Compute(0.2, 0.25, 1);
        Check("M/M Ca2 = 1", vMM.Ca2, 1, 1e-12);
        Check("M/M Cs2 = 1", vMM.Cs2, 1, 1e-12);
        var vMG = MGcModel.Compute(0.2, 0.25, 1, 16);
        Check("M/G Ca2 = 1", vMG.Ca2, 1, 1e-12);
        Check("M/G Cs2 = variance x mu^2 (16 x 0.25^2 = 1)", vMG.Cs2, 16 * 0.25 * 0.25, 1e-12);
        var vGG = GGcModel.Compute(0.2, 0.25, 1, 0.6, 0.4);
        Check("G/G Ca2 stays 0.6", vGG.Ca2, 0.6, 1e-12);
        Check("G/G Cs2 stays 0.4", vGG.Cs2, 0.4, 1e-12);

        // Preemptive priority, course 7-process example
        double[] arr = { 0, 5, 7, 8, 9, 16, 20 }, svc = { 11, 12, 9, 14, 20, 12, 20 };
        int[] pri = { 2, 2, 1, 2, 3, 2, 3 };
        var r1 = SimulationEngine.Run(Jobs(arr, svc, pri), 1, true);
        Check("Priority M/M/1 avg turnaround", r1.AverageTimeInSystem, 40.429, 0.001);
        Check("Priority M/M/1 avg wait", r1.AverageWaitingTime, 26.429, 0.001);
        Check("Priority M/M/1 avg response", r1.AverageResponseTime, 25.143, 0.001);
        Check("Priority M/M/1 utilization", r1.ServerUtilization, 1.0, 1e-9);
        Check("Priority M/M/1 p1 split in 2 segments", r1.Customers[0].Segments.Count, 2, 0);
        var r2 = SimulationEngine.Run(Jobs(arr, svc, pri), 2, true);
        Check("Priority M/M/2 avg turnaround", r2.AverageTimeInSystem, 22.0, 0.001);
        Check("Priority M/M/2 avg wait", r2.AverageWaitingTime, 8.0, 0.001);
        Check("Priority M/M/2 avg response", r2.AverageResponseTime, 6.714, 0.001);

        // FIFO worked examples
        var f1 = SimulationEngine.Run(Jobs(new double[] { 0, 3, 5, 8, 12, 16, 19, 24 }, new double[] { 16, 7, 8, 9, 10, 13, 14, 7 }, new int[8].Select(_ => 1).ToArray()), 1, false);
        Check("FIFO M/M/1 avg turnaround", f1.AverageTimeInSystem, 37.125);
        Check("FIFO M/M/1 avg wait", f1.AverageWaitingTime, 26.625);
        var f2 = SimulationEngine.Run(Jobs(new double[] { 0, 6, 9, 13, 15, 18, 23, 28 }, new double[] { 22, 8, 18, 5, 17, 3, 2, 3 }, new int[8].Select(_ => 1).ToArray()), 2, false);
        Check("FIFO M/M/2 avg turnaround", f2.AverageTimeInSystem, 17.375);
        Check("FIFO M/M/2 avg wait", f2.AverageWaitingTime, 7.625);

        // Cumulative Poisson table (mean m = 2.8): same CP values.
        var pt = SimulationService.CumulativePoissonTable(2.8);
        double[] cpExp = { 0.06081, 0.23107, 0.46945, 0.69193, 0.84767, 0.93488, 0.97558, 0.99186 };
        for (int i = 0; i < cpExp.Length; i++) Check($"Poisson(2.8) CP row {i + 1}", pt[i].Cp, cpExp[i], 0.000011);
        Check("Poisson(2.8) last CP >= 0.99999", pt[^1].Cp >= 0.99999 ? 1 : 0, 1, 0);
        Check("Poisson(2.8) first row is x = 0", pt[0].X, 0, 0);
        Check("Poisson(2.8) lookup row 1 = 0", pt[0].Lookup, 0, 0);
        for (int i = 1; i < pt.Count; i++)
            Check($"Poisson(2.8) lookup row {i + 1} = previous CP + 0.00001", pt[i].Lookup, pt[i - 1].Cp + 0.00001, 1e-9);
        Check("Poisson(2.8) stops when CP reached 1.0 (built while CP < 1.0)", pt[^1].Cp >= SimulationService.CpTarget ? 1 : 0, 1, 0);

        // Approximate-match interarrival draw (lookup): a random number falls in lookup range -> returns x
        // Using the 2.8 table: [0, 0.06081] -> 0, (0.06082, 0.23107] -> 1, etc.
        Check("DrawInterarrival(2.8 table, 0.0) = 0", SimulationService.DrawInterarrival(pt, 0.0), 0, 0);
        Check("DrawInterarrival(2.8 table, 0.05) = 0", SimulationService.DrawInterarrival(pt, 0.05), 0, 0);
        Check("DrawInterarrival(2.8 table, 0.10) = 1", SimulationService.DrawInterarrival(pt, 0.10), 1, 0);
        Check("DrawInterarrival(2.8 table, 0.50) = 3", SimulationService.DrawInterarrival(pt, 0.50), 3, 0);
        Check("DrawInterarrival(2.8 table, 0.99) = 7", SimulationService.DrawInterarrival(pt, 0.99), 7, 0);

        // Dataset
        var d = new ZellburyDataService();
        Check("Female rows", d.GetRecordedCustomers(CounterType.FemaleCounter).Count, 80, 0);
        Check("Male rows", d.GetRecordedCustomers(CounterType.MaleCounter).Count, 70, 0);

        // Every model x servers x discipline x counter runs and serves everybody (no run length)
        var sim = new SimulationService(d);
        int combos = 0;
        foreach (var ctr in new[] { CounterType.FemaleCounter, CounterType.MaleCounter })
        foreach (var m in Enum.GetValues<ArrivalServiceModel>())
        foreach (var c in new[] { 1, 2, 3 })
        foreach (var pre in new[] { false, true })
        {
            var est0 = d.GetEstimate(ctr);
            var o = sim.Run(ctr, m, c, pre, est0.Lambda, est0.Mu, 20260101);   // explicit seed: deterministic
            bool ok = o.Result.Customers.Count == o.Result.CpTrace.Count
                && o.Result.Customers.Count >= 1
                && o.Result.Customers[0].InterArrivalTime == 0
                && o.Result.Customers[0].ArrivalTime == 0
                && o.Result.Customers.Zip(o.Result.Customers.Skip(1), (x, y) => y.ArrivalTime >= x.ArrivalTime).All(b => b)
                && o.Result.Customers.All(x => x.IsCompleted)
                && o.Result.Customers.All(x => Math.Abs(x.Segments.Sum(s => s.End - s.Start) - x.ServiceTime) < 1e-6)
                && o.Result.UtilizationPerServer.All(u => u <= 1 + 1e-9);
            combos++;
            if (!pre) Console.WriteLine($"      {ctr,-13} {o.ModelName,-5} customers={o.Result.Customers.Count,3} CP={o.Result.FinalCp:0.#####} busy U={o.Result.ServerUtilization:0.000}  stopped: {o.Result.StoppedBy}");
            if (ok) _pass++; else { _fail++; Console.WriteLine($"FAIL  run {ctr} {m} c={c} preemptive={pre}"); }
        }

        // randomness / seeding (no horizon)
        var sim2 = new SimulationService(d); var e2 = d.GetEstimate(CounterType.FemaleCounter);
        string Sig(RunOutput o) => string.Join(";", o.Result.Customers.Select(x => $"{x.ArrivalTime:0.######},{x.ServiceTime:0.######},{x.Priority}"));
        var s1a = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 12345);
        var s1b = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 12345);
        var s2 = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 54321);
        Check("Same seed gives the identical run", Sig(s1a) == Sig(s1b) && s1a.Result.AverageWaitingTime == s1b.Result.AverageWaitingTime ? 1 : 0, 1, 0);
        Check("Different seeds give different runs", Sig(s1a) != Sig(s2) ? 1 : 0, 1, 0);
        var u1 = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu);
        var u2 = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu);
        Check("Two runs without a seed differ (each run uses fresh random numbers)", Sig(u1) != Sig(u2) ? 1 : 0, 1, 0);
        Check("Run records PoissonMean = 1/lambda (mean inter-arrival)", u1.Result.PoissonMean, 1.0 / e2.Lambda, 1e-12);
        Check("Customer count equals Poisson table row count", u1.Result.Customers.Count, u1.Result.CpTrace.Count, 0);
        Check("History records every run", sim2.History.Count, 5, 0);
        sim2.ClearHistory();
        Check("Clear history empties the list", sim2.History.Count, 0, 0);
        Check("Same seed still gives the same run after Clear history",
            Sig(sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 12345)) == Sig(s1a) ? 1 : 0, 1, 0);
        Console.WriteLine($"PASS  {combos} simulator combinations (2 counters x 3 models x 3 server counts x 2 disciplines) served every customer");

        // Lookup-table sanity: M/M interarrivals come from table (integer minutes), arrivals are cumulative.
        {
            var dd2 = new ZellburyDataService(); var ss2 = new SimulationService(dd2);
            var e = dd2.GetEstimate(CounterType.FemaleCounter);
            var o = ss2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e.Lambda, e.Mu, 777);
            bool interIsInt = o.Result.Customers.Skip(1).All(c => Math.Abs(c.InterArrivalTime - Math.Round(c.InterArrivalTime)) < 1e-9);
            bool cum = true;
            for (int i = 1; i < o.Result.Customers.Count; i++)
                cum &= Math.Abs(o.Result.Customers[i].ArrivalTime - (o.Result.Customers[i - 1].ArrivalTime + o.Result.Customers[i].InterArrivalTime)) < 1e-9;
            Check("M/M interarrivals are integer minutes from lookup table", interIsInt ? 1 : 0, 1, 0);
            Check("M/M arrival times are cumulative sums of interarrivals", cum ? 1 : 0, 1, 0);
            Check("First customer arrival is 0 ", o.Result.Customers[0].ArrivalTime, 0, 0);

            // service is exponential and rounded to 2 decimal places
            double sum = 0; int n = 0, nonInt = 0;
            for (int r = 0; r < 200; r++)
                foreach (var c in ss2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e.Lambda, e.Mu, 9000 + r).Result.Customers)
                { sum += c.ServiceTime; n++; if (Math.Abs(c.ServiceTime * 100 - Math.Round(c.ServiceTime * 100)) > 1e-6) nonInt++; }
            Check("M service mean is ~1/mu (within 15%, rounding)", sum / n / (1 / e.Mu), 1.0, 0.15);
            Check("M service is rounded to 2 decimal places", (double)nonInt / n == 0.0 ? 1 : 0, 1, 0);
        }

        // event trace / t / CI / replications
        {
            double[] arr7 = { 0, 5, 7, 8, 9, 16, 20 }, svc7 = { 11, 12, 9, 14, 20, 12, 20 };
            int[] pri7 = { 2, 2, 1, 2, 3, 2, 3 };
            foreach (var c in new[] { 1, 2 })
            {
                var rr = SimulationEngine.Run(Jobs(arr7, svc7, pri7), c, true);
                var lg = rr.EventLog;
                Check($"Event trace (priority, c={c}): 14 events = 7 arrivals + 7 departures", lg.Count, 14, 0);
                Check($"Event trace (c={c}): clock never goes backwards", lg.Zip(lg.Skip(1), (a, b) => b.Clock >= a.Clock).All(x => x) ? 1 : 0, 1, 0);
                Check($"Event trace (c={c}): the arrival of P3 at t=7 interrupts P1", lg.Any(e => e.Clock == 7 && e.Event == "P3 arrives" && e.StateChange.Contains("interrupts P1")) ? 1 : 0, 1, 0);
                Check($"Event trace (c={c}): empty and idle at the end", lg[^1].QueueLength == 0 && lg[^1].BusyServers == 0 ? 1 : 0, 1, 0);
            }
            Check("t(0.975, df=9)", StatisticsService.TCritical95(9), 2.262, 0.0005);
            Check("t(0.975, df=29)", StatisticsService.TCritical95(29), 2.045, 0.0005);

            var g2 = new SimpleRandom(4242); int cover = 0, trials = 2000;
            for (int t = 0; t < trials; t++)
            {
                var xs = new List<double>();
                for (int i = 0; i < 30; i++) xs.Add(10 + 3 * Math.Sqrt(-2 * Math.Log(g2.NextUniform())) * Math.Cos(2 * Math.PI * g2.NextUniform()));
                double mMean = StatisticsService.Mean(xs), h = StatisticsService.CiHalfWidth95(xs);
                if (Math.Abs(mMean - 10) <= h) cover++;
            }
            Check("95% CI covers the true mean in about 95% of 2000 trials (n=30)", (double)cover / trials, 0.95, 0.02);

            var dd3 = new ZellburyDataService(); var ss3 = new SimulationService(dd3); var e0 = dd3.GetEstimate(CounterType.FemaleCounter);
            var rs = ss3.RunReplications(CounterType.FemaleCounter, ArrivalServiceModel.MM, 2, false, e0.Lambda, e0.Mu, 40);
            Check("Replications: 40 runs recorded in the history", ss3.History.Count, 40, 0);
            var waits = ss3.History.Select(h => h.AvgWait).ToList();
            var w = rs.Stats[0];
            Check("Replications: mean wait equals the mean of the 40 runs", w.Mean, waits.Average(), 1e-9);
            Check("Replications: CI half-width = t(0.975,39) x s / sqrt(40)", w.HalfWidth, StatisticsService.TCritical95(39) * StatisticsService.StdDev(waits) / Math.Sqrt(40), 1e-9);
            Check("Replications: runs differ (std dev > 0)", w.StdDev > 0 ? 1 : 0, 1, 0);
        }

        // CSV has no RunLength column
        {
            var dd4 = new ZellburyDataService(); var ss4 = new SimulationService(dd4); var e = dd4.GetEstimate(CounterType.FemaleCounter);
            ss4.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e.Lambda, e.Mu, 1);
            Check("CSV header contains no RunLength", SimulationService.CsvHeader.Contains("RunLength") ? 0 : 1, 1, 0);
            Check("CSV header contains no seed column", SimulationService.CsvHeader.Contains("seed", StringComparison.OrdinalIgnoreCase) ? 0 : 1, 1, 0);
            Check("CSV rows have as many fields as the header", ss4.HistoryCsv().Split('\n', StringSplitOptions.RemoveEmptyEntries).All(l => l.Split(',').Length == SimulationService.CsvHeader.Split(',').Length) ? 1 : 0, 1, 0);
        }


        // ---- four time frames and the teacher's inter-arrival convention ----
        {
            var dd = new ZellburyDataService();
            foreach (var (ctr, n, lamExp, starts) in new[] { (CounterType.FemaleCounter, 80, 0.4040, new[] { 1, 17, 40, 59 }), (CounterType.MaleCounter, 70, 0.3366, new[] { 1, 15, 39, 51 }) })
            {
                var rows = dd.GetRecordedCustomers(ctr); var est = dd.GetEstimate(ctr);
                Check($"{ctr}: {n} customers and {n} inter-arrival times (window-start 0s are counted)", est.GapCount == n && rows.Count == n ? 1 : 0, 1, 0);
                Check($"{ctr}: first arrival of each of the 4 frames has inter-arrival 0", starts.All(id => rows.First(r => r.Id == id).InterArrivalTime == 0) ? 1 : 0, 1, 0);
                Check($"{ctr}: no gap is measured across frames (largest gap stays below 15 min)", rows.Max(r => r.InterArrivalTime) < 15 ? 1 : 0, 1, 0);
                Check($"{ctr}: lambda = n / sum of inter-arrival times", est.Lambda, lamExp, 0.0005);
                Check($"{ctr}: mean gap equals the histogram files' mean", est.MeanGap, ctr == CounterType.FemaleCounter ? 2.475 : 2.97143, 0.0006);
            }
            var f = dd.GetRecordedCustomers(CounterType.FemaleCounter);
            Check("Female 16:30 (first arrival of 16:20-17:20) has inter-arrival 0, not 13 min after 16:17", f.First(r => ZellburyDataService.ToClock(r.ArrivalTime) == "16:30").InterArrivalTime, 0, 0);
        }

        // ---- average inter-arrival (sum / n incl. first 0) and utilization ----
        {
            var ia = SimulationEngine.Run(Jobs(new double[] { 0, 3, 5, 8 }, new double[] { 4, 2, 6, 1 }, new[] { 1, 1, 1, 1 }), 2, false);
            Check("Average inter-arrival = sum / n incl. first 0 (0+3+2+3)/4", ia.AverageInterArrival, 2.0, 1e-12);
            var sh = SimulationEngine.Run(Jobs(new double[] { 0, 1, 2, 3, 4 }, new double[] { 5, 3, 4, 2, 6 }, new[] { 1, 1, 1, 1, 1 }), 3, false);
            Check("Total utilization = busy / (c x total time)", sh.ServerUtilization, sh.BusyTimePerServer.Sum() / (3 * sh.SimulationEndTime), 1e-12);
        }

        // ---- the page inputs are RATES per minute (course convention): rho = lambda / (c * mu); service rounded to 2 decimals ----
        {
            var d5 = new ZellburyDataService(); var s5 = new SimulationService(d5);

            // matrix: every model x servers x discipline x several (lambda, mu) pairs, including the teacher's 1.45 / 9.87
            var pairs = new (double lam, double mu)[] { (1.45, 9.87), (0.40404, 0.50955), (0.5, 0.5), (0.2, 1), (1.45, 0.5), (50, 100), (0.01, 0.2), (0.1, 2), (0.33, 0.033), (1, 1) };
            int total = 0, bad = 0;
            foreach (var m in Enum.GetValues<ArrivalServiceModel>())
            foreach (var c in new[] { 1, 2, 3 })
            foreach (var pre in new[] { false, true })
            foreach (var (lam, mu) in pairs)
            {
                total++;
                try
                {
                    var o = s5.Run(CounterType.FemaleCounter, m, c, pre, lam, mu, 5000 + total);
                    var r = o.Result;
                    bool ok = r.Customers.Count >= 1 && r.Customers.All(x => x.IsCompleted)
                        && Math.Abs(r.PoissonMean - 1.0 / lam) < 1e-9
                        && Math.Abs(o.Theory.Rho - lam / (c * mu)) < 1e-9
                        && o.Theory.IsStable == (lam / (c * mu) < 1)
                        && double.IsFinite(r.AverageWaitingTime) && r.AverageWaitingTime >= -1e-9
                        && double.IsFinite(r.AverageTimeInSystem) && r.AverageTimeInSystem >= r.AverageWaitingTime - 1e-9
                        && r.ServerUtilization >= -1e-9 && r.ServerUtilization <= 1 + 1e-9
                        && r.Customers.All(x => x.ServiceTime >= 0 && double.IsFinite(x.ArrivalTime) && double.IsFinite(x.ServiceTime));
                    if (!ok) { bad++; Console.WriteLine($"FAIL  lambda {lam}, mu {mu}, {o.ModelName}, c={c}, preemptive={pre}"); }
                }
                catch (Exception ex) { bad++; Console.WriteLine($"FAIL  lambda {lam}, mu {mu}, {m}, c={c}, preemptive={pre}: {ex.Message}"); }
            }
            Check($"{total} model/server/discipline/value combinations: no errors, NaN or negative times, rho = lambda/(c*mu)", bad, 0, 0);

            // the teacher's test: lambda = 1.45, mu = 9.87 -> rho = 1.45 / 9.87 = 0.147 (stable); results must NOT be all zero
            var t0 = s5.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, 1.45, 9.87, 1);
            Check("Teacher's inputs 1.45 / 9.87: rho = 1.45/9.87 = 0.1469", t0.Theory.Rho, 1.45 / 9.87, 1e-9);
            Check("Teacher's inputs 1.45 / 9.87: theory is stable", t0.Theory.IsStable ? 1 : 0, 1, 0);
            double wSum = 0, uSum = 0, zeroSvc = 0, nSvc = 0;
            for (int i = 0; i < 100; i++)
            {
                var o = s5.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, 1.45, 9.87, 8000 + i);
                wSum += o.Result.AverageWaitingTime; uSum += o.Result.ServerUtilization;
                foreach (var cu in o.Result.Customers) { nSvc++; if (cu.ServiceTime == 0) zeroSvc++; }
            }
            Check("Teacher's inputs 1.45 / 9.87: average wait over 100 runs is not zero", wSum / 100 > 0.01 ? 1 : 0, 1, 0);
            Check("Teacher's inputs 1.45 / 9.87: server utilization is not zero", uSum / 100 > 0.05 ? 1 : 0, 1, 0);
            Check("Teacher's inputs 1.45 / 9.87: fewer than 20% of services are 0 (2-decimal rounding)", zeroSvc / nSvc < 0.2 ? 1 : 0, 1, 0);

            // mu < lambda is an unstable queue: theory says so, the simulation still runs a finite number of customers
            var un = s5.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, 1.45, 0.5, 2);
            Check("mu < lambda (1.45 / 0.5): theory reports an unstable queue", un.Theory.IsStable ? 0 : 1, 1, 0);
            Check("mu < lambda (1.45 / 0.5): the simulation still serves every customer", un.Result.Customers.All(x => x.IsCompleted) ? 1 : 0, 1, 0);
        }

        Console.WriteLine($"\n{_pass} passed, {_fail} failed");
        return _fail == 0 ? 0 : 1;
    }
}
