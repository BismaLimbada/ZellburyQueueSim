namespace ZellburyQueueSim.Models;

/// <summary>One piece of service a customer received on one server (a preempted customer has several).</summary>
public record Segment(int Server, double Start, double End);

/// <summary>
/// A customer at a Zellbury counter. Times are simulation minutes (or minutes since midnight for recorded data).
/// Course table columns: Arrival, Inter-arrival, Service, Priority, First start, End,
/// Turnaround = End - Arrival, Wait = Turnaround - Service, Response = First start - Arrival.
/// </summary>
public class Customer
{
    public int Id { get; set; }
    public double InterArrivalTime { get; set; }
    public double ArrivalTime { get; set; }
    /// <summary>First time the customer got a server (the "First start" / "ST" column).</summary>
    public double ServiceStartTime { get; set; }
    public double ServiceTime { get; set; }
    public double ServiceEndTime { get; set; }
    /// <summary>1 = highest priority (lowest number wins). Recorded data has no priorities (all 1).</summary>
    public int Priority { get; set; } = 1;
    public bool IsCompleted { get; set; }
    public List<Segment> Segments { get; set; } = new();

    public double TurnaroundTime => ServiceEndTime - ArrivalTime;
    public double TimeInSystem => TurnaroundTime;
    /// <summary>Wait = Turnaround - Service (includes time spent back in the queue after a preemption).</summary>
    public double WaitingTime => Math.Max(0, TurnaroundTime - ServiceTime + 1e-9) < 1e-6 ? 0 : TurnaroundTime - ServiceTime;
    /// <summary>Response = First start - Arrival.</summary>
    public double ResponseTime => ServiceStartTime - ArrivalTime;
}
