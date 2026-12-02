namespace ZellburyQueueSim.Engine;

public enum EventKind { Departure = 0, Arrival = 1 }

/// <summary>An event on the Future Event List. Token is used to discard a departure that was cancelled by a preemption.</summary>
public sealed record SimEvent(double Time, EventKind Kind, int CustomerId, int Server, long Token);

/// <summary>
/// Future Event List: a min-heap ordered by (time, kind, insertion order). At equal times a Departure is handled
/// before an Arrival, so a server that frees up at time t is idle for a customer arriving at t.
/// </summary>
public class FutureEventList
{
    private readonly PriorityQueue<SimEvent, (double, int, long)> _heap = new();
    private long _seq;
    public bool IsEmpty => _heap.Count == 0;
    public void Schedule(double time, EventKind kind, int customerId, int server = 0, long token = 0) =>
        _heap.Enqueue(new SimEvent(time, kind, customerId, server, token), (time, (int)kind, _seq++));
    public SimEvent PopNext() => _heap.Dequeue();
}
