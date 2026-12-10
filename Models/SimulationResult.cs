namespace ZellburyQueueSim.Models;

public readonly record struct QueueLengthSample(double Time, int QueueLength);

/// <summary>One row of the event trace table (as in the lecture notes): clock, event, state change, queue length, servers busy.</summary>
public record EventLogRow(int No, double Clock, string Event, string StateChange, int QueueLength, int BusyServers);

public record PriorityStat(int Priority, int Count, double AvgTurnaround, double AvgWait, double AvgResponse, double AvgService, double AvgInterArrival);

/// <summary>One row of the cumulative Poisson table: x (inter-arrival minutes), P(x), CP (5 decimals) and the "cumulative lookup" column.
/// A random number that falls in [Lookup, next Lookup) maps to this x via an approximate-match lookup.</summary>
public record PoissonRow(int X, double Pmf, double Cp, double Lookup);

/// <summary>Workings of the empirical inverse transform for one customer (only for the G parts of a model).
/// R = random number, I = interval number i = ceiling(R*n), Raw = x(i-1) + a(i)*(R-(i-1)/n) before rescaling.
/// A field is null when that quantity was not drawn empirically (for example M arrivals or the first customer).</summary>
public record DrawTrace(int No, double? GapR, int? GapI, double? GapRaw, double? SvcR, int? SvcI, double? SvcRaw);

/// <summary>Output of one run: per-customer records plus aggregates.</summary>
public class SimulationResult
{
    public List<Customer> Customers { get; set; } = new();
    public List<QueueLengthSample> QueueLengthTrace { get; set; } = new();
    /// <summary>Every event the engine processed, in time order (arrivals and departures).</summary>
    public List<EventLogRow> EventLog { get; set; } = new();
    public int Servers { get; set; } = 1;
    public bool Preemptive { get; set; }
    public int CustomersServed { get; set; }

    public double AverageInterArrival { get; set; }
    public double AverageWaitingTime { get; set; }        // Wait = Turnaround - Service
    public double AverageServiceTime { get; set; }
    public double AverageTimeInSystem { get; set; }       // Turnaround
    public double AverageResponseTime { get; set; }
    public double AverageQueueLength { get; set; }        // time-weighted Lq
    public int MaximumQueueLength { get; set; }

    public double[] BusyTimePerServer { get; set; } = Array.Empty<double>();
    public double[] UtilizationPerServer { get; set; } = Array.Empty<double>();
    /// <summary>Total utilization = total busy time / (c x total time).</summary>
    public double ServerUtilization { get; set; }
    public double SimulationEndTime { get; set; }

    /// <summary>Cumulative Poisson table (mean = 1/lambda) used as a lookup for inter-arrival minutes.</summary>
    public List<PoissonRow> CpTrace { get; set; } = new();
    /// <summary>Last CP of the table.</summary>
    public double FinalCp { get; set; }
    /// <summary>Mean of the Poisson table = mean inter-arrival time (1/lambda).</summary>
    public double PoissonMean { get; set; }
    public string StoppedBy { get; set; } = "";
    /// <summary>Per-customer workings of the empirical (G) variates, one entry per customer.</summary>
    public List<DrawTrace> Draws { get; set; } = new();

    public List<PriorityStat> PriorityStats { get; set; } = new();

    public double AverageNumberInSystem => AverageQueueLength + ServerUtilization * Servers;
}
