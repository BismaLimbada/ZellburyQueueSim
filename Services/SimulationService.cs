using ZellburyQueueSim.Engine;
using ZellburyQueueSim.Models;
using ZellburyQueueSim.Queueing;

namespace ZellburyQueueSim.Services;

public enum ArrivalServiceModel { MM, MG, GG }

public record RunOutput(
    SimulationResult Result, CounterEstimate Estimate, double Lambda, double Mu, TheoreticalResult Theory,
    (double Wq, double Service, double W, double Lq, double Utilization, int N) Observed,
    string ModelName, int Servers, bool Preemptive);

/// <summary>
/// Builds the customers for a run (lambda, mu and the run length in minutes are typed in; the number of customers is random) and hands them to the engine.
///   M/M and M/G arrivals: cumulative Poisson table (mean = lambda) used as a lookup. For every minute of the run one 5-digit
///                         random number gives x = arrivals in that minute; each of the x arrivals is placed at a uniformly
///                         random point inside the minute (together this is a true Poisson process, Ca^2 = 1).
///   G/G arrivals: empirical gaps (inverse transform on the counter's data, rescaled to 1/lambda) added up until the run length.
///   First arrival: random in every model (first Poisson arrival / first empirical gap); the clock starts at 0 with no customer.
///   Service times are continuous (never rounded), so the mean service time is 1/mu.
///   M arrivals / service : X = -ln(U)/rate (rate from the counter's data)
///   G arrivals / service : empirical inverse transform with linear interpolation on the counter's sorted data
///   M/M: exp + exp,  M/G: exp arrivals + empirical service,  G/G: empirical + empirical.
/// All U values come from the LCG (fixed m, a, b). Every run creates a new generator with an automatic seed that is never displayed or exported.
/// </summary>
/// <summary>One line of the run history (every press of Run is recorded).</summary>
public record RunRecord(
    int No, DateTime Time, string Counter, string Model, int Servers, string Discipline, double Lambda, double Mu,
    int Customers, double FinalCp, double AvgWait, double AvgTurnaround, double AvgResponse, double AvgQueueLength,
    double Utilization, double EndTime, int RunLength);

/// <summary>One KPI over N replications: mean, standard deviation, 95% confidence interval, min, max (and the theoretical value).</summary>
public record ReplicationStat(string Name, string Unit, double Mean, double StdDev, double HalfWidth, double Min, double Max, double? Theory)
{
    public double Low => Mean - HalfWidth;
    public double High => Mean + HalfWidth;
    public bool? TheoryInside => Theory is null ? null : Theory >= Low && Theory <= High;
}

public record ReplicationSummary(int N, List<ReplicationStat> Stats, RunOutput Last);

public class SimulationService
{
    private readonly ZellburyDataService _data;
    private readonly List<RunRecord> _history = new();
    public IReadOnlyList<RunRecord> History => _history;

    public void ClearHistory() => _history.Clear();

    public static string CsvHeader => "Run,Time,Counter,Model,Servers,Discipline,Lambda,Mu,RunLength,Customers,FinalCP,AvgWait,AvgTurnaround,AvgResponse,AvgQueueLength,Utilization,EndTime";
    public string HistoryCsv(string? counter = null)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder(CsvHeader + "\n");
        foreach (var r in _history.Where(h => counter is null || h.Counter == counter))
            sb.AppendLine(string.Join(",", r.No, r.Time.ToString("yyyy-MM-dd HH:mm:ss"), r.Counter, r.Model, r.Servers, r.Discipline,
                r.Lambda.ToString("0.######", inv), r.Mu.ToString("0.######", inv), r.RunLength, r.Customers, r.FinalCp.ToString("0.#####", inv),
                r.AvgWait.ToString("0.####", inv), r.AvgTurnaround.ToString("0.####", inv), r.AvgResponse.ToString("0.####", inv),
                r.AvgQueueLength.ToString("0.####", inv), r.Utilization.ToString("0.####", inv), r.EndTime.ToString("0.##", inv)));
        return sb.ToString();
    }
    public SimulationService(ZellburyDataService data) => _data = data;

    /// <summary>
    /// Independent replications: the same configuration run n times, each with its own automatic seed (so each is a different random run).
    /// For every KPI the mean over the n runs is reported with a 95% confidence interval t(0.975, n-1) x s / sqrt(n).
    /// Every replication is also recorded in the run history.
    /// </summary>
    public ReplicationSummary RunReplications(CounterType counter, ArrivalServiceModel model, int servers, bool preemptive,
                                              double lambda, double mu, int horizon, int n)
    {
        var outs = new List<RunOutput>();
        for (int i = 0; i < n; i++) outs.Add(Run(counter, model, servers, preemptive, lambda, mu, horizon));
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

    // Priority classes (the field data has none): P(1)=0.3, P(2)=0.4, P(3)=0.3, drawn from the same LCG.
    public static readonly double[] PriorityCumulative = { 0.3, 0.7, 1.0 };

    /// <summary>Stop building the Poisson table when the cumulative probability reaches this value (teacher: table up to CP = 0.99999).</summary>
    public const double CpTarget = 0.99999;
    public const int MaxCustomers = 2000;
    /// <summary>Safety cap on the number of rows of the Poisson table.</summary>
    public const int MaxRows = 1000;
    /// <summary>Safety cap on the minutes drawn while waiting for the first arrival.</summary>
    public const int MaxMinutes = 100000;
    public const double MinLambda = 0.01, MaxLambda = 50;   // e^-lambda underflows for large lambda
    public const int MinHorizon = 1, MaxHorizon = 600;

    /// <summary>
    /// Cumulative Poisson table, as done in class: P(x) = e^-m m^x / x!, CP(x) = sum of P(0..x), x = 0, 1, 2, ...
    /// with m = lambda = arrival RATE per minute (for example m = 0.2 when the mean gap is 5 min).
    /// Rows are added until the unrounded CP reaches <see cref="CpTarget"/>. CP is stored rounded to 5 decimals.
    /// "Cumulative lookup" is 0.00000 for the first row and previous CP + 0.00001 for every later row, so that row x
    /// owns the 5-digit random numbers from its lookup value to its CP. The table is a LOOKUP table for the number of
    /// arrivals per minute (see <see cref="DrawArrivals"/>); it does not fix the number of customers.
    /// </summary>
    public static List<PoissonRow> CumulativePoissonTable(double mean)
    {
        var rows = new List<PoissonRow>();
        double p = Math.Exp(-mean), cp = 0, prevCp = 0;
        for (int x = 0; x < MaxRows; x++)
        {
            cp += p;
            double cpRounded = Math.Round(cp, 5);
            double lookup = x == 0 ? 0 : Math.Round(prevCp + 0.00001, 5);
            rows.Add(new PoissonRow(x, p, cpRounded, lookup));
            if (ShouldStop(cp)) break;
            prevCp = cpRounded;
            p *= mean / (x + 1);
        }
        return rows;
    }

    /// <summary>THE STOPPING RULE. Change it here only: stop adding rows to the Poisson table once CP has reached the target.</summary>
    public static bool ShouldStop(double cumulativeProbability) => cumulativeProbability >= CpTarget;

    /// <summary>
    /// Table lookup: the number of arrivals x for the 5-digit random number r5 (0..99999) = the row with Lookup &lt;= r5 &lt;= CP.
    /// Compared as integers (value x 100000) to avoid floating-point trouble; above the last CP the last row is used.
    /// </summary>
    public static int DrawArrivals(IReadOnlyList<PoissonRow> table, int r5)
    {
        foreach (var row in table)
        {
            long lo = (long)Math.Round(row.Lookup * 100000), hi = (long)Math.Round(row.Cp * 100000);
            if (r5 >= lo && r5 <= hi) return row.X;
        }
        return table[^1].X;
    }

    public RunOutput Run(CounterType counter, ArrivalServiceModel model, int servers, bool preemptive, double lambda, double mu,
                         int horizon = 60, long? seed = null)
    {
        if (!(lambda > 0) || !(mu > 0)) throw new ArgumentException("lambda and mu must be positive");
        if (lambda < MinLambda || lambda > MaxLambda) throw new ArgumentException($"lambda must be between {MinLambda} and {MaxLambda}");
        if (horizon < MinHorizon || horizon > MaxHorizon) throw new ArgumentException($"run length must be between {MinHorizon} and {MaxHorizon} minutes");
        var est = _data.GetEstimate(counter, null);
        // empirical (G) variates keep the shape of the data but are rescaled to the lambda / mu that were entered
        double scaleGap = est.MeanGap > 0 ? (1 / lambda) / est.MeanGap : 1;
        double scaleSvc = est.MeanService > 0 ? (1 / mu) / est.MeanService : 1;
        // every run gets a NEW generator with a random starting seed (the optional seed is only for the self-test)
        var rng = seed is null ? new LcgRandom() : new LcgRandom(seed.Value);
        var table = CumulativePoissonTable(lambda);

        // 1. arrival times (the first arrival is random in every model; the clock starts at 0 with an empty counter)
        var arrivals = new List<double>();
        int minutesDrawn = 0;
        if (model == ArrivalServiceModel.GG)
        {
            // empirical gaps added up: the first gap is the time of the first arrival; keep adding until the run length is reached
            double t = 0;
            while (arrivals.Count < MaxCustomers)
            {
                t += rng.NextEmpirical(est.SortedGaps) * scaleGap;
                if (t >= horizon && arrivals.Count > 0) break;
                arrivals.Add(t);
            }
        }
        else
        {
            // one 5-digit random number per minute -> x arrivals in that minute, each at a uniformly random point inside the minute
            for (int minute = 0; arrivals.Count < MaxCustomers; minute++)
            {
                if (minute >= horizon && arrivals.Count > 0) break;      // run length reached and somebody has arrived
                if (minute >= MaxMinutes) { if (arrivals.Count == 0) arrivals.Add(minute + rng.NextUniform()); break; }   // safety cap
                int x = DrawArrivals(table, rng.NextFiveDigit());
                minutesDrawn = minute + 1;
                var inMinute = new List<double>(x);
                for (int j = 0; j < x; j++) inMinute.Add(minute + rng.NextUniform());
                inMinute.Sort();
                foreach (var tt in inMinute) if (arrivals.Count < MaxCustomers) arrivals.Add(tt);
            }
        }

        // 2. service time and priority of every customer
        var list = new List<Customer>();
        for (int k = 1; k <= arrivals.Count; k++)
        {
            double gap = k == 1 ? 0 : arrivals[k - 1] - arrivals[k - 2];   // the first customer has no gap (shown as 0)
            // continuous service time (not rounded): its mean is 1/mu, so the simulated load is the entered rho
            double svc = model == ArrivalServiceModel.MM ? rng.NextExponential(mu) : rng.NextEmpirical(est.SortedService) * scaleSvc;
            double u = rng.NextUniform();
            int prio = u < PriorityCumulative[0] ? 1 : u < PriorityCumulative[1] ? 2 : 3;
            list.Add(new Customer { Id = k, InterArrivalTime = gap, ArrivalTime = arrivals[k - 1], ServiceTime = svc, Priority = prio });
        }

        var res = SimulationEngine.Run(list, servers, preemptive);
        res.CpTrace = table;
        res.FinalCp = table[^1].Cp;
        res.PoissonMean = lambda;
        res.HorizonMinutes = horizon;
        string tableText = $"Poisson table with mean m = lambda = {lambda:0.####} ({table.Count} rows, built until CP reached {CpTarget}, last CP {res.FinalCp:0.#####})";
        bool capped = list.Count >= MaxCustomers;
        res.StoppedBy = model == ArrivalServiceModel.GG
            ? (capped ? $"safety cap of {MaxCustomers} customers reached; " : $"empirical gaps were added up until the time reached the run length of {horizon} min; ")
              + $"{list.Count} customer(s) arrived. The {tableText} is shown for reference only and is not used to draw arrivals in G/G"
            : (capped ? $"safety cap of {MaxCustomers} customers reached after {minutesDrawn} min; "
               : minutesDrawn > horizon ? $"no customer arrived in the first {horizon} min, so minutes were drawn until the first arrival (minute {minutesDrawn}); "
               : $"one 5-digit random number was drawn for each of the {horizon} minute(s) of the run; ")
              + $"{list.Count} customer(s) arrived. Each number was looked up in the {tableText}";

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
            res.AverageResponseTime, res.AverageQueueLength, res.ServerUtilization, res.SimulationEndTime, horizon));
        return output;
    }
}
