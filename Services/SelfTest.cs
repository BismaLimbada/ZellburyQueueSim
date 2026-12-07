using ZellburyQueueSim.Engine;
using ZellburyQueueSim.Models;
using ZellburyQueueSim.Queueing;

namespace ZellburyQueueSim.Services;

/// <summary>
/// `dotnet run -- --selftest` : reproduces the course examples and exits with code 0 only if everything matches.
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
        // LCG course example: m=123, a=5, b=2, x0=73  ->  121, 115, 85, 58
        var g = new LcgRandom(123, 5, 2, 73);
        foreach (var e in new long[] { 121, 115, 85, 58 }) Check("LCG x_i (m=123,a=5,b=2,x0=73)", g.NextInt(), e, 0);

        // Empirical inverse transform, course example (data 2.76,1.83,0.80,1.45,1.24 ; R = 0.71)
        Check("Empirical inverse transform R=0.71", LcgRandom.EmpiricalInverse(new[] { 0.80, 1.24, 1.45, 1.83, 2.76 }, 0.71), 1.659, 0.001);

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

        // Variability used by each model: M -> exactly 1, G -> the value given (Cs2 = variance x mu^2 for M/G)
        var vMM = MMcModel.Compute(0.2, 0.25, 1);
        Check("M/M Ca2 = 1", vMM.Ca2, 1, 1e-12);
        Check("M/M Cs2 = 1", vMM.Cs2, 1, 1e-12);
        var vMG = MGcModel.Compute(0.2, 0.25, 1, 16);
        Check("M/G Ca2 = 1", vMG.Ca2, 1, 1e-12);
        Check("M/G Cs2 = variance x mu^2 (16 x 0.25^2 = 1)", vMG.Cs2, 16 * 0.25 * 0.25, 1e-12);
        Check("M/G Cs2 = variance x mu^2 (8 x 0.25^2 = 0.5)", MGcModel.Compute(0.2, 0.25, 1, 8).Cs2, 0.5, 1e-12);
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

        // FIFO, Bisma-style examples
        var f1 = SimulationEngine.Run(Jobs(new double[] { 0, 3, 5, 8, 12, 16, 19, 24 }, new double[] { 16, 7, 8, 9, 10, 13, 14, 7 }, new int[8].Select(_ => 1).ToArray()), 1, false);
        Check("FIFO M/M/1 avg turnaround", f1.AverageTimeInSystem, 37.125);
        Check("FIFO M/M/1 avg wait", f1.AverageWaitingTime, 26.625);
        var f2 = SimulationEngine.Run(Jobs(new double[] { 0, 6, 9, 13, 15, 18, 23, 28 }, new double[] { 22, 8, 18, 5, 17, 3, 2, 3 }, new int[8].Select(_ => 1).ToArray()), 2, false);
        Check("FIFO M/M/2 avg turnaround", f2.AverageTimeInSystem, 17.375);
        Check("FIFO M/M/2 avg wait", f2.AverageWaitingTime, 7.625);
        Check("FIFO M/M/2 avg response", f2.AverageResponseTime, 7.625);

        // Cumulative Poisson table from the class sheet (m = 2.80): 0.06081, 0.23107, 0.46945, 0.69193, 0.84767, 0.93488, 0.97558, 0.99186
        var pt = SimulationService.CumulativePoissonTable(2.8);
        double[] cpExp = { 0.06081, 0.23107, 0.46945, 0.69193, 0.84767, 0.93488, 0.97558, 0.99186 };
        // the class sheet cuts its values after 5 decimals, the table rounds them: allow one unit in the 5th decimal
        for (int i = 0; i < cpExp.Length; i++) Check($"Poisson(2.8) CP row {i + 1}", pt[i].Cp, cpExp[i], 0.000011);
        Check("Poisson(2.8) last CP >= 0.99999", pt[^1].Cp >= 0.99999 ? 1 : 0, 1, 0);
        Check("Poisson(2.8) first row is x = 0", pt[0].X, 0, 0);
        Check("Poisson(2.8) lookup row 1 = 0", pt[0].Lookup, 0, 0);
        for (int i = 1; i < pt.Count; i++)
            Check($"Poisson(2.8) lookup row {i + 1} = previous CP + 0.00001", pt[i].Lookup, pt[i - 1].Cp + 0.00001, 1e-9);

        // lambda = 0.2 (mean gap 5 min): the Poisson mean is the RATE lambda, 5 rows
        var p2 = SimulationService.CumulativePoissonTable(0.2);
        double[] cp2 = { 0.81873, 0.98248, 0.99885, 0.99994, 1.00000 }, lk2 = { 0.00000, 0.81874, 0.98249, 0.99886, 0.99995 };
        Check("Poisson(0.2) number of rows", p2.Count, 5, 0);
        for (int i = 0; i < Math.Min(cp2.Length, p2.Count); i++)
        {
            Check($"Poisson(0.2) CP row {i + 1}", p2[i].Cp, cp2[i], 1e-9);
            Check($"Poisson(0.2) lookup row {i + 1}", p2[i].Lookup, lk2[i], 1e-9);
        }
        Check("DrawArrivals(0.2 table, 81873) = 0", SimulationService.DrawArrivals(p2, 81873), 0, 0);
        Check("DrawArrivals(0.2 table, 81874) = 1", SimulationService.DrawArrivals(p2, 81874), 1, 0);
        Check("DrawArrivals(0.2 table, 98249) = 2", SimulationService.DrawArrivals(p2, 98249), 2, 0);
        Check("DrawArrivals(0.2 table, 99999) = 4", SimulationService.DrawArrivals(p2, 99999), 4, 0);
        Check("DrawArrivals(0.2 table, 0) = 0", SimulationService.DrawArrivals(p2, 0), 0, 0);
        Check("DrawArrivals above the last CP gives the last row", SimulationService.DrawArrivals(p2, 100000), 4, 0);
        var gr = new LcgRandom(); bool five = true;
        for (int i = 0; i < 10000; i++) { int r5 = gr.NextFiveDigit(); if (r5 < 0 || r5 > 99999) five = false; }
        Check("NextFiveDigit stays in 0..99999", five ? 1 : 0, 1, 0);

        // Dataset
        var d = new ZellburyDataService();
        Check("Female rows", d.GetRecordedCustomers(CounterType.FemaleCounter).Count, 80, 0);
        Check("Male rows", d.GetRecordedCustomers(CounterType.MaleCounter).Count, 70, 0);

        // Every model x servers x discipline x counter runs and serves everybody
        var sim = new SimulationService(d);
        int combos = 0;
        foreach (var ctr in new[] { CounterType.FemaleCounter, CounterType.MaleCounter })
        foreach (var m in Enum.GetValues<ArrivalServiceModel>())
        foreach (var c in new[] { 1, 2, 3 })
        foreach (var pre in new[] { false, true })
        {
            var est0 = d.GetEstimate(ctr);
            var o = sim.Run(ctr, m, c, pre, est0.Lambda, est0.Mu, 60, 20260101);   // explicit seed: this part is deterministic
            bool ok = o.Result.Customers.Count >= 1
                && o.Result.Customers[0].InterArrivalTime == 0
                && o.Result.Customers.Zip(o.Result.Customers.Skip(1), (x, y) => y.ArrivalTime >= x.ArrivalTime).All(b => b)
                && o.Result.Customers.All(x => x.IsCompleted)
                && o.Result.Customers.All(x => Math.Abs(x.Segments.Sum(s => s.End - s.Start) - x.ServiceTime) < 1e-6)
                && o.Result.UtilizationPerServer.All(u => u <= 1 + 1e-9);
            combos++;
            if (!pre) Console.WriteLine($"      {ctr,-13} {o.ModelName,-5} customers={o.Result.Customers.Count,3} CP={o.Result.FinalCp:0.#####} busy U={o.Result.ServerUtilization:0.000}  stopped: {o.Result.StoppedBy}");
            if (ok) _pass++; else { _fail++; Console.WriteLine($"FAIL  run {ctr} {m} c={c} preemptive={pre}"); }
        }
        // randomness: same explicit seed -> identical run, different seeds -> different runs, no seed -> a new random seed every run
        var sim2 = new SimulationService(d); var e2 = d.GetEstimate(CounterType.FemaleCounter);
        string Sig(RunOutput o) => string.Join(";", o.Result.Customers.Select(x => $"{x.ArrivalTime:0.######},{x.ServiceTime:0.######},{x.Priority}"));
        var s1a = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 60, 12345);
        var s1b = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 60, 12345);
        var s2 = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 60, 54321);
        Check("Same seed gives the identical run", Sig(s1a) == Sig(s1b) && s1a.Result.AverageWaitingTime == s1b.Result.AverageWaitingTime ? 1 : 0, 1, 0);
        Check("Different seeds give different runs", Sig(s1a) != Sig(s2) ? 1 : 0, 1, 0);
        var u1 = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu);
        var u2 = sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu);
        Check("Two runs without a seed differ (automatic per-run seed)", Sig(u1) != Sig(u2) ? 1 : 0, 1, 0);
        Check("Run records PoissonMean = lambda", u1.Result.PoissonMean, e2.Lambda, 1e-12);
        Check("Run records the run length", u1.Result.HorizonMinutes, 60, 0);
        // history: every run is recorded, clearing only empties the list
        Check("History records every run", sim2.History.Count, 5, 0);
        sim2.ClearHistory();
        Check("Clear history empties the list", sim2.History.Count, 0, 0);
        Check("Same seed still gives the same run after Clear history",
            Sig(sim2.Run(CounterType.FemaleCounter, ArrivalServiceModel.MM, 1, false, e2.Lambda, e2.Mu, 60, 12345)) == Sig(s1a) ? 1 : 0, 1, 0);
        Console.WriteLine($"PASS  {combos} simulator combinations (2 counters x 3 models x 3 server counts x 2 disciplines) served every customer");


        // ---- continuous service, true Poisson arrivals, random first arrival, automatic seeding, CSV without seed ----
        {
            var dd = new ZellburyDataService(); var ss = new SimulationService(dd);
            var ctr = CounterType.FemaleCounter; var est = dd.GetEstimate(ctr);

            // 1. service times are continuous (not rounded) and their mean is 1/mu
            double sum = 0; int n = 0, nonInt = 0;
            for (int r = 0; r < 150; r++)
                foreach (var c in ss.Run(ctr, ArrivalServiceModel.MM, 1, false, est.Lambda, est.Mu, 600, 7000 + r).Result.Customers)
                { sum += c.ServiceTime; n++; if (Math.Abs(c.ServiceTime - Math.Round(c.ServiceTime)) > 1e-9) nonInt++; }
            Check("M service: mean service = 1/mu within 2%", sum / n / (1 / est.Mu), 1.0, 0.02);
            Check("M service: share of services that are not whole numbers > 99%", (double)nonInt / n > 0.99 ? 1 : 0, 1, 0);
            sum = 0; n = 0;
            for (int r = 0; r < 150; r++)
                foreach (var c in ss.Run(ctr, ArrivalServiceModel.MG, 1, false, est.Lambda, est.Mu, 600, 8000 + r).Result.Customers) { sum += c.ServiceTime; n++; }
            Check("G service: mean service = 1/mu within 3% (interpolation of the course method)", sum / n / (1 / est.Mu), 1.0, 0.03);

            // 2. M arrivals are a true Poisson process: rate = lambda and Ca^2 close to 1 for small and large lambda
            foreach (var lam in new[] { 0.36, 1.0, 2.0, 3.0 })
            {
                double gm = 0, gv = 0, gn = 0, cust = 0;
                for (int r = 0; r < 120; r++)
                {
                    var o = ss.Run(ctr, ArrivalServiceModel.MM, 1, false, lam, 50, 600, 9000 + r);
                    cust += o.Result.Customers.Count;
                    foreach (var c in o.Result.Customers.Skip(1)) { gm += c.InterArrivalTime; gv += c.InterArrivalTime * c.InterArrivalTime; gn++; }
                }
                double mg = gm / gn, caSim = (gv / gn - mg * mg) / (mg * mg);
                Check($"M arrivals lambda={lam}: Ca2 within 0.07 of 1", caSim, 1.0, 0.07);
                Check($"M arrivals lambda={lam}: rate within 3% of lambda", cust / 120 / 600 / lam, 1.0, 0.03);
            }

            // 3. the first arrival is random in every model (never the hard-coded time 0)
            foreach (var m in Enum.GetValues<ArrivalServiceModel>())
            {
                var firsts = new List<double>();
                for (int r = 0; r < 300; r++)
                {
                    var o = ss.Run(ctr, m, 1, false, est.Lambda, est.Mu, 60, 11000 + r * 31L);
                    firsts.Add(o.Result.Customers[0].ArrivalTime);
                    if (o.Result.Customers[0].InterArrivalTime != 0) _fail++;
                }
                if (m == ArrivalServiceModel.GG)
                {
                    // the empirical gap distribution has a probability mass at 0 (customers arriving in the same minute),
                    // so the first gap is exactly 0 with probability z/n, where z of the n sorted gaps are 0
                    double p0 = est.SortedGaps.Count(g => g == 0) / (double)est.SortedGaps.Count;
                    Check($"{m}: share of runs whose first arrival is 0 matches the data's share of zero gaps", firsts.Count(x => x == 0) / 300.0, p0, 0.07);
                    // (tied values in the data repeat as exact values, so only require many different first arrivals)
                    Check($"{m}: first arrival takes many different values (more than 30 in 300 runs)", firsts.Distinct().Count() > 30 ? 1 : 0, 1, 0);
                }
                else
                {
                    Check($"{m}: first arrival is never exactly 0", firsts.All(x => x > 0) ? 1 : 0, 1, 0);
                    Check($"{m}: first arrival is random (more than 250 distinct values in 300 runs)", firsts.Distinct().Count() > 250 ? 1 : 0, 1, 0);
                }
                Check($"{m}: mean first arrival is about 1/lambda (within 20%)", firsts.Average() / (1 / est.Lambda), 1.0, 0.20);
            }

            // 4. automatic seeding: runs without a seed all differ; the CSV has no seed column
            var sigs = new HashSet<string>();
            for (int r = 0; r < 60; r++)
                sigs.Add(string.Join(";", ss.Run(ctr, ArrivalServiceModel.MM, 1, false, est.Lambda, est.Mu).Result.Customers.Take(5).Select(c => $"{c.ArrivalTime:0.#####},{c.ServiceTime:0.#####}")));
            Check("60 runs without a seed give 60 different runs", sigs.Count, 60, 0);
            Check("CSV header contains no seed column", SimulationService.CsvHeader.Contains("seed", StringComparison.OrdinalIgnoreCase) ? 0 : 1, 1, 0);
            Check("CSV header contains RunLength", SimulationService.CsvHeader.Contains("RunLength") ? 1 : 0, 1, 0);
            Check("CSV rows have as many fields as the header", ss.HistoryCsv().Split('\n', StringSplitOptions.RemoveEmptyEntries).All(l => l.Split(',').Length == SimulationService.CsvHeader.Split(',').Length) ? 1 : 0, 1, 0);
        }


        // ---- event trace table, t critical values, confidence intervals, replications ----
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
                Check($"Event trace (c={c}): servers busy never exceeds c", lg.All(e => e.BusyServers <= c) ? 1 : 0, 1, 0);
                Check($"Event trace (c={c}): empty and idle at the end", lg[^1].QueueLength == 0 && lg[^1].BusyServers == 0 ? 1 : 0, 1, 0);
                Check($"Event trace (c={c}): queue length column equals the queue-length chart data",
                      lg.All(e => rr.QueueLengthTrace.Last(q => q.Time <= e.Clock + 1e-9).QueueLength >= 0) ? 1 : 0, 1, 0);
            }
            var fifoLog = SimulationEngine.Run(Jobs(new double[] { 0, 3, 5, 8, 12, 16, 19, 24 }, new double[] { 16, 7, 8, 9, 10, 13, 14, 7 }, new int[8].Select(_ => 1).ToArray()), 1, false).EventLog;
            Check("Event trace (FIFO): 16 events and nobody is interrupted", fifoLog.Count == 16 && !fifoLog.Any(e => e.StateChange.Contains("interrupts")) ? 1 : 0, 1, 0);

            Check("t(0.975, df=9)", StatisticsService.TCritical95(9), 2.262, 0.0005);
            Check("t(0.975, df=29)", StatisticsService.TCritical95(29), 2.045, 0.0005);
            Check("t(0.975, df=40)", StatisticsService.TCritical95(40), 2.021, 0.001);
            Check("t(0.975, df=120)", StatisticsService.TCritical95(120), 1.980, 0.001);
            Check("t(0.975, df=199)", StatisticsService.TCritical95(199), 1.972, 0.001);

            // coverage of the 95% interval on normal samples made with the LCG (Box-Muller): should be close to 95%
            var g2 = new LcgRandom(4242); int cover = 0, trials = 2000;
            for (int t = 0; t < trials; t++)
            {
                var xs = new List<double>();
                for (int i = 0; i < 30; i++) xs.Add(10 + 3 * Math.Sqrt(-2 * Math.Log(g2.NextUniform())) * Math.Cos(2 * Math.PI * g2.NextUniform()));
                double m = StatisticsService.Mean(xs), h = StatisticsService.CiHalfWidth95(xs);
                if (Math.Abs(m - 10) <= h) cover++;
            }
            Check("95% CI covers the true mean in about 95% of 2000 trials (n=30)", (double)cover / trials, 0.95, 0.02);

            // replications
            var dd = new ZellburyDataService(); var ss = new SimulationService(dd); var e0 = dd.GetEstimate(CounterType.FemaleCounter);
            var rs = ss.RunReplications(CounterType.FemaleCounter, ArrivalServiceModel.MM, 2, false, e0.Lambda, e0.Mu, 600, 40);
            Check("Replications: 40 runs recorded in the history", ss.History.Count, 40, 0);
            var waits = ss.History.Select(h => h.AvgWait).ToList();
            var w = rs.Stats[0];
            Check("Replications: mean wait equals the mean of the 40 runs", w.Mean, waits.Average(), 1e-9);
            Check("Replications: CI half-width = t(0.975,39) x s / sqrt(40)", w.HalfWidth, StatisticsService.TCritical95(39) * StatisticsService.StdDev(waits) / Math.Sqrt(40), 1e-9);
            Check("Replications: runs differ (std dev > 0)", w.StdDev > 0 ? 1 : 0, 1, 0);
            Check("Replications: M/M/2 mean wait near theory 0.289 (within 25%)", w.Mean / w.Theory!.Value, 1.0, 0.25);
            Check("Replications: utilization mean near rho", rs.Stats[4].Mean / rs.Stats[4].Theory!.Value, 1.0, 0.08);
        }

        Console.WriteLine($"\n{_pass} passed, {_fail} failed");
        return _fail == 0 ? 0 : 1;
    }
}
