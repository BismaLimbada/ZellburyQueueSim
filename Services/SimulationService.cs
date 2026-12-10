using ZellburyQueueSim.Engine;
using ZellburyQueueSim.Models;
using ZellburyQueueSim.Queueing;

namespace ZellburyQueueSim.Services;

public enum ArrivalServiceModel { MM, MG, GG }

public record RunOutput(
    SimulationResult Result, CounterEstimate Estimate, double Lambda, double Mu, TheoreticalResult Theory,
    (double Wq, double Service, double W, double Lq, double Utilization, int N) Observed,
    string ModelName, int Servers, bool Preemptive);

/// <summary>One line of the run history (every press of Run is recorded).</summary>
public record RunRecord(
    int No, DateTime Time, string Counter, string Model, int Servers, string Discipline, double Lambda, double Mu,
    int Customers, double FinalCp, double AvgWait, double AvgTurnaround, double AvgResponse, double AvgQueueLength,
    double Utilization, double EndTime);

/// <summary>One KPI over N replications: mean, standard deviation, 95% confidence interval, min, max (and the theoretical value).</summary>
public record ReplicationStat(string Name, string Unit, double Mean, double StdDev, double HalfWidth, double Min, double Max, double? Theory)
{
    public double Low => Mean - HalfWidth;
    public double High => Mean + HalfWidth;
    public bool? TheoryInside => Theory is null ? null : Theory >= Low && Theory <= High;
}

public record ReplicationSummary(int N, List<ReplicationStat> Stats, RunOutput Last);

/// <summary>
/// Generates customers and runs the discrete-event simulation.
///
/// Lookup-table generation logic:
///   1. Build a cumulative Poisson table P(x) = e^-m * m^x / x!, CP = sum P(0..x), x = 0,1,2,...
///      with mean m = 1/lambda = mean inter-arrival time (minutes). Rows are added while cumulative
///      probability is less than 1.0 (practically until CP >= 0.99999), as instructed.
///   2. The table is used as a LOOKUP table for inter-arrival time (minutes between arrivals):
///      draw U, find the last row where Lookup <= U (approximate-match lookup) and take x as the gap.
///   3. Generate one customer per table row (so no run length is typed in):
///      - Customer 1: inter-arrival = 0, arrival time = 0.
///      - Customer k>1: inter-arrival = lookup(U, table), arrival = previous arrival + inter-arrival.
///   4. Service time is exponential: ROUND(-meanService * ln(U), 2) = ROUND(-ln(U) / mu, 2), rounded to 2 decimal
///      places. For G service the empirical inverse transform is used (rescaled to 1/mu) and rounded to 2 decimals.
///   5. For G/G arrivals the gaps are drawn from the empirical data (rescaled to 1/lambda) instead of the
///      Poisson lookup; the same number of customers (table row count) is generated so there is no run length.
/// All U values come from the simple random function (System.Random).
/// Every run creates a new generator, so repeated runs give different results.
/// </summary>
public class SimulationService
{
    private readonly ZellburyDataService _data;
    private readonly List<RunRecord> _history = new();
    public IReadOnlyList<RunRecord> History => _history;

    public void ClearHistory() => _history.Clear();

    public static string CsvHeader => "Run,Time,Counter,Model,Servers,Discipline,Lambda,Mu,Customers,FinalCP,AvgWait,AvgTurnaround,AvgResponse,AvgQueueLength,Utilization,EndTime";
    public string HistoryCsv(string? counter = null)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder(CsvHeader + "\n");
        foreach (var r in _history.Where(h => counter is null || h.Counter == counter))
            sb.AppendLine(string.Join(",", r.No, r.Time.ToString("yyyy-MM-dd HH:mm:ss"), r.Counter, r.Model, r.Servers, r.Discipline,
                r.Lambda.ToString("0.######", inv), r.Mu.ToString("0.######", inv), r.Customers, r.FinalCp.ToString("0.#####", inv),
                r.AvgWait.ToString("0.####", inv), r.AvgTurnaround.ToString("0.####", inv), r.AvgResponse.ToString("0.####", inv),
                r.AvgQueueLength.ToString("0.####", inv), r.Utilization.ToString("0.####", inv), r.EndTime.ToString("0.##", inv)));
        return sb.ToString();
    }
    public SimulationService(ZellburyDataService data) => _data = data;

    /// <summary>
    /// Independent replications: the same configuration run n times, each with fresh random numbers (so each is a different random run).
    /// For every KPI the mean over the n runs is reported with a 95% confidence interval t(0.975, n-1) x s / sqrt(n).
    /// Every replication is also recorded in the run history.
    /// </summary>
    public ReplicationSummary RunReplications(CounterType counter, ArrivalServiceModel model, int servers, bool preemptive,
                                              double lambda, double mu, int n)
    {
        var outs = new List<RunOutput>();
        for (int i = 0; i < n; i++) outs.Add(Run(counter, model, servers, preemptive, lambda, mu));
        var th = outs[0].Theory;
        ReplicationStat Make(string name, string unit, Func<SimulationResult, double> f, double? theory)
        {
            var v = outs.Select(o => f(o.Result)).ToList();
            return new ReplicationStat(name, unit, StatisticsService.Mean(v), StatisticsService.StdDev(v),
                                       StatisticsService.CiHalfWidth95(v), v.Min(), v.Max(), theory);
        }
        var stats = new List<ReplicationStat>
        {
            Make("Average wait", "min", r => r.AverageWaitingTime, th.IsStable ? th.Wq : null),
            Make("Average time in system (turnaround)", "min", r => r.AverageTimeInSystem, th.IsStable ? th.W : null),
            Make("Average response time", "min", r => r.AverageResponseTime, th.IsStable && !preemptive ? th.Wq : null),
            Make("Average queue length (Lq)", "customers", r => r.AverageQueueLength, th.IsStable ? th.Lq : null),
            Make("Server utilization", "", r => r.ServerUtilization, th.IsStable ? th.Rho : null),
            Make("Customers served", "", r => r.Customers.Count, null),
        };
        return new ReplicationSummary(n, stats, outs[^1]);
    }

    // Priority classes (the field data has none): P(1)=0.3, P(2)=0.4, P(3)=0.3, drawn from the same random function.
    public static readonly double[] PriorityCumulative = { 0.3, 0.7, 1.0 };

    /// <summary>Practical upper bound used as "cumulative probability reached 1.0" (Poisson CP approaches 1 asymptotically).</summary>
    public const double CpTarget = 0.99999;
    public const int MaxCustomers = 2000;
    /// <summary>Safety cap on the number of rows of the Poisson table.</summary>
    public const int MaxRows = 1000;
    public const double MinLambda = 0.01, MaxLambda = 50;   // e^-lambda underflows for large lambda

    /// <summary>
    /// Cumulative Poisson table (lookup table): P(x) = e^-m * m^x / x!, CP(x) = sum P(0..x), x = 0, 1, 2, ...
    /// with mean m = mean inter-arrival time in minutes. Rows are added while the cumulative probability is
    /// less than 1.0 (i.e. until CP reaches ~1.0; we stop at CpTarget to avoid an infinite tail).
    /// "Cumulative lookup" is 0.00000 for the first row and previous CP + 0.00001 for every later row,
    /// so an approximate-match lookup of a random number U picks row x when U falls in its range.
    /// </summary>
    public static List<PoissonRow> CumulativePoissonTable(double mean)
    {
        var rows = new List<PoissonRow>();
        double p = Math.Exp(-mean), cp = 0;
        for (int x = 0; x < MaxRows; x++)
        {
            cp += p;
            double cpRounded = Math.Round(cp, 5);
            double lookup = x == 0 ? 0 : Math.Round(rows[^1].Cp + 0.00001, 5);
            rows.Add(new PoissonRow(x, p, cpRounded, lookup));
            // "keep on generating ... until the cumulative probability is less than 1.0"
            // => continue while CP < 1.0; stop once it has effectively reached 1.0.
            if (cp >= CpTarget) break;
            p *= mean / (x + 1);
        }
        return rows;
    }

    /// <summary>Approximate-match lookup: returns the x of the last row whose Lookup <= r.</summary>
    public static int DrawInterarrival(IReadOnlyList<PoissonRow> table, double r)
    {
        int result = table[0].X;
        foreach (var row in table)
        {
            if (r >= row.Lookup) result = row.X;
            else break;
        }
        return result;
    }


    /// <summary>Interval number i = ceiling(R * n) (1..n) used by the empirical inverse transform.</summary>
    public static int EmpiricalInterval(int n, double r) => Math.Min(Math.Max((int)Math.Ceiling(r * n), 1), n);

    public RunOutput Run(CounterType counter, ArrivalServiceModel model, int servers, bool preemptive, double lambda, double mu,
                         long? seed = null)
    {
        if (!(lambda > 0) || !(mu > 0)) throw new ArgumentException("lambda and mu must be positive");
        if (lambda < MinLambda || lambda > MaxLambda) throw new ArgumentException($"lambda must be between {MinLambda} and {MaxLambda}");
        var est = _data.GetEstimate(counter, null);
        // empirical (G) variates keep the shape of the data but are rescaled to the lambda / mu that were entered
        double scaleGap = est.MeanGap > 0 ? (1 / lambda) / est.MeanGap : 1;
        double scaleSvc = est.MeanService > 0 ? (1 / mu) / est.MeanService : 1;
        // every run gets a NEW generator (the optional seed is only for the self-test)
        var rng = seed is null ? new SimpleRandom() : new SimpleRandom((int)seed.Value);

        // Poisson table mean = mean inter-arrival time = 1/lambda (minutes).
        double meanInterarrival = 1.0 / lambda;
        var table = CumulativePoissonTable(meanInterarrival);
        int n = Math.Min(table.Count, MaxCustomers);

        // 1. Generate arrival & service times (one per table row, no run length).
        var list = new List<Customer>();
        var draws = new List<DrawTrace>();
        double arrivalTime = 0;
        for (int i = 0; i < n; i++)
        {
            double interarrival;
            double? gapR = null, gapRaw = null, svcR = null, svcRaw = null;
            int? gapI = null, svcI = null;
            if (i == 0)
            {
                // First customer: inter-arrival 0, arrival at time 0 (first row of the table).
                interarrival = 0;
                arrivalTime = 0;
            }
            else if (model == ArrivalServiceModel.GG)
            {
                // G/G: empirical gap (rescaled to 1/lambda) instead of Poisson lookup.
                // same draw as before (one U, then the teacher's empirical inverse transform); the workings are kept for the page
                gapR = rng.NextUniform();
                gapI = EmpiricalInterval(est.SortedGaps.Count, gapR.Value);
                gapRaw = SimpleRandom.EmpiricalInverse(est.SortedGaps, gapR.Value);
                interarrival = gapRaw.Value * scaleGap;
                arrivalTime += interarrival;
            }
            else
            {
                // M/M and M/G: inter-arrival from Poisson lookup table (approximate-match lookup).
                interarrival = DrawInterarrival(table, rng.NextUniform());
                arrivalTime += interarrival;
            }

            // Service time: ROUND(-mean*ln(U), 2), rounded to 2 decimal places (whole-minute rounding turned short services into 0).
            double svc;
            if (model == ArrivalServiceModel.MM)
                svc = Math.Round(rng.NextExponential(mu), 2, MidpointRounding.AwayFromZero);
            else
            {
                svcR = rng.NextUniform();
                svcI = EmpiricalInterval(est.SortedService.Count, svcR.Value);
                svcRaw = SimpleRandom.EmpiricalInverse(est.SortedService, svcR.Value);
                svc = Math.Round(svcRaw.Value * scaleSvc, 2, MidpointRounding.AwayFromZero);
            }
            double u = rng.NextUniform();
            int prio = u < PriorityCumulative[0] ? 1 : u < PriorityCumulative[1] ? 2 : 3;
            list.Add(new Customer { Id = i + 1, InterArrivalTime = interarrival, ArrivalTime = arrivalTime, ServiceTime = svc, Priority = prio });
            draws.Add(new DrawTrace(i + 1, gapR, gapI, gapRaw, svcR, svcI, svcRaw));
        }

        var res = SimulationEngine.Run(list, servers, preemptive);
        res.Draws = draws;
        res.CpTrace = table;
        res.FinalCp = table[^1].Cp;
        res.PoissonMean = meanInterarrival;
        string tableText = $"Poisson table with mean inter-arrival m = 1/lambda = {meanInterarrival:0.####} min ({table.Count} rows, built while CP < 1.0; last CP {res.FinalCp:0.#####})";
        res.StoppedBy = model == ArrivalServiceModel.GG
            ? $"{list.Count} customer(s) generated (one per table row, no run length). Inter-arrivals drawn from empirical gaps (rescaled to 1/lambda)."
            : $"{list.Count} customer(s) generated (one per table row, no run length). Each inter-arrival was drawn by an approximate-match lookup of a random number in the table. {tableText}.";

        string name = model switch { ArrivalServiceModel.MM => $"M/M/{servers}", ArrivalServiceModel.MG => $"M/G/{servers}", _ => $"G/G/{servers}" };
        var theory = model switch
        {
            ArrivalServiceModel.MM => MMcModel.Compute(lambda, mu, servers),
            ArrivalServiceModel.MG => MGcModel.Compute(lambda, mu, servers, est.Cs2 / (mu * mu)),
            _ => GGcModel.Compute(lambda, mu, servers, est.Ca2, est.Cs2)
        };
        var output = new RunOutput(res, est, lambda, mu, theory, _data.GetObserved(counter, null), name, servers, preemptive);
        _history.Add(new RunRecord(_history.Count + 1, DateTime.Now,
            counter == CounterType.FemaleCounter ? "Female" : "Male", name, servers, preemptive ? "Preemptive priority" : "FIFO",
            lambda, mu, res.Customers.Count, res.FinalCp, res.AverageWaitingTime, res.AverageTimeInSystem,
            res.AverageResponseTime, res.AverageQueueLength, res.ServerUtilization, res.SimulationEndTime));
        return output;
    }
}
