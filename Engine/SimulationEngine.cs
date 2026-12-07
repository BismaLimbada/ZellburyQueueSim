using ZellburyQueueSim.Models;

namespace ZellburyQueueSim.Engine;

/// <summary>
/// Next-event (future event list) simulation of a c-server counter with ONE common queue.
///
/// FIFO:                 the queue is ordered by arrival; a customer is never interrupted.
/// Preemptive priority:  preemptive-resume. Lower number = higher priority; same priority = FIFO (by original arrival).
///                       When a customer arrives, no server is idle, and its priority is STRICTLY higher than the
///                       lowest-priority job in service, that job is interrupted (its remaining time is kept) and goes back
///                       to the queue; it resumes later on whichever server frees up. Equal or lower priority never preempts.
/// Server choice:        the idle server with the lowest index takes the job (all idle -> server 1).
///                       If several running jobs share the lowest priority, the one on the lowest server index is interrupted.
/// Events:               Arrival and Departure. Every service piece is stored as a Segment (server, start, end) for the Gantt chart.
/// </summary>
public static class SimulationEngine
{
    private sealed class Job
    {
        public Customer C = null!;
        public double Remaining;
        public bool Started;
    }

    private sealed class Server
    {
        public Job? Running;
        public double SegStart;
        public long Token;
        public double Busy;
    }

    public static SimulationResult Run(IReadOnlyList<Customer> input, int servers, bool preemptive)
    {
        var customers = input.Select(c => new Customer
        {
            Id = c.Id, ArrivalTime = c.ArrivalTime, InterArrivalTime = c.InterArrivalTime,
            ServiceTime = c.ServiceTime, Priority = c.Priority
        }).OrderBy(c => c.ArrivalTime).ThenBy(c => c.Id).ToList();
        var byId = customers.ToDictionary(c => c.Id);
        var jobs = customers.ToDictionary(c => c.Id, c => new Job { C = c, Remaining = c.ServiceTime });

        var fel = new FutureEventList();
        foreach (var c in customers) fel.Schedule(c.ArrivalTime, EventKind.Arrival, c.Id);

        var srv = Enumerable.Range(0, servers).Select(_ => new Server()).ToArray();
        // queue ordering key: FIFO -> (arrival, id); priority -> (priority, arrival, id)
        var queue = new List<Job>();
        var trace = new List<QueueLengthSample> { new(0, 0) };
        var log = new List<EventLogRow>();
        string evText = "", change = "";
        string Fmt(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        double clock = 0, last = 0, areaQ = 0;
        int maxQ = 0;
        long tokenSeq = 0;

        Job? PopBest()
        {
            if (queue.Count == 0) return null;
            Job best = queue[0];
            foreach (var j in queue)
                if (Better(j, best)) best = j;
            queue.Remove(best);
            return best;
        }
        bool Better(Job x, Job y)
        {
            if (preemptive && x.C.Priority != y.C.Priority) return x.C.Priority < y.C.Priority;
            if (x.C.ArrivalTime != y.C.ArrivalTime) return x.C.ArrivalTime < y.C.ArrivalTime;
            return x.C.Id < y.C.Id;
        }

        void StartOn(int s, Job j)
        {
            var sv = srv[s];
            sv.Running = j; sv.SegStart = clock; sv.Token = ++tokenSeq;
            if (!j.Started) { j.Started = true; j.C.ServiceStartTime = clock; }
            fel.Schedule(clock + j.Remaining, EventKind.Departure, j.C.Id, s, sv.Token);
        }
        void CloseSegment(int s)
        {
            var sv = srv[s];
            var j = sv.Running!;
            double len = clock - sv.SegStart;
            sv.Busy += len;
            if (len > 0 || j.C.ServiceTime == 0) j.C.Segments.Add(new Segment(s + 1, sv.SegStart, clock));
        }
        void Sample()
        {
            if (trace[^1].Time == clock) trace[^1] = new QueueLengthSample(clock, queue.Count);
            else trace.Add(new QueueLengthSample(clock, queue.Count));
            maxQ = Math.Max(maxQ, queue.Count);
        }

        while (!fel.IsEmpty)
        {
            var ev = fel.PopNext();
            if (ev.Kind == EventKind.Departure && srv[ev.Server].Token != ev.Token) continue; // cancelled by preemption
            clock = ev.Time;
            areaQ += queue.Count * (clock - last);
            last = clock;

            if (ev.Kind == EventKind.Arrival)
            {
                var j = jobs[ev.CustomerId];
                evText = $"P{j.C.Id} arrives";
                int idle = Array.FindIndex(srv, s => s.Running is null);
                if (idle >= 0) { StartOn(idle, j); change = $"Server {idle + 1} is idle: P{j.C.Id} starts service"; }
                else
                {
                    int victim = -1;
                    if (preemptive)
                    {
                        // lowest-priority running job (largest number); ties -> lowest server index
                        for (int s = 0; s < servers; s++)
                            if (victim < 0 || srv[s].Running!.C.Priority > srv[victim].Running!.C.Priority) victim = s;
                        if (j.C.Priority >= srv[victim].Running!.C.Priority) victim = -1;
                    }
                    if (victim >= 0)
                    {
                        var v = srv[victim].Running!;
                        CloseSegment(victim);
                        v.Remaining -= clock - srv[victim].SegStart;
                        if (v.Remaining < 1e-12) v.Remaining = 0;
                        srv[victim].Running = null;
                        queue.Add(v);
                        StartOn(victim, j);
                        change = $"All servers busy; P{j.C.Id} (priority {j.C.Priority}) interrupts P{v.C.Id} (priority {v.C.Priority}) on Server {victim + 1}; P{v.C.Id} returns to the queue with {Fmt(v.Remaining)} min left";
                    }
                    else { queue.Add(j); change = "All servers busy: joins the queue"; }
                }
            }
            else
            {
                var sv = srv[ev.Server];
                var done = sv.Running!;
                CloseSegment(ev.Server);
                done.Remaining = 0;
                done.C.ServiceEndTime = clock; done.C.IsCompleted = true;
                sv.Running = null;
                var next = PopBest();
                evText = $"P{done.C.Id} departs (Server {ev.Server + 1})";
                change = $"P{done.C.Id} leaves the system";
                if (next is not null)
                {
                    bool resumed = next.Started;
                    StartOn(ev.Server, next);
                    change += resumed ? $"; Server {ev.Server + 1} resumes P{next.C.Id} ({Fmt(next.Remaining)} min left)" : $"; Server {ev.Server + 1} starts P{next.C.Id} from the queue";
                }
                else change += $"; Server {ev.Server + 1} becomes idle";
            }
            Sample();
            log.Add(new EventLogRow(log.Count + 1, clock, evText, change, queue.Count, srv.Count(x => x.Running is not null)));
        }

        double total = Math.Max(clock, 1e-9);
        var res = new SimulationResult
        {
            Customers = customers, QueueLengthTrace = trace, EventLog = log, Servers = servers, Preemptive = preemptive,
            CustomersServed = customers.Count(c => c.IsCompleted), SimulationEndTime = clock,
            MaximumQueueLength = maxQ, AverageQueueLength = areaQ / total,
            BusyTimePerServer = srv.Select(s => s.Busy).ToArray(),
            UtilizationPerServer = srv.Select(s => s.Busy / total).ToArray(),
            ServerUtilization = srv.Sum(s => s.Busy) / (servers * total)
        };
        Summarise(res);
        return res;
    }

    /// <summary>Fills the averages and the priority-wise table from the per-customer rows.</summary>
    public static void Summarise(SimulationResult r)
    {
        var done = r.Customers.Where(c => c.IsCompleted).ToList();
        if (done.Count == 0) return;
        r.AverageInterArrival = r.Customers.Skip(1).Select(c => c.InterArrivalTime).DefaultIfEmpty(0).Average();
        r.AverageServiceTime = done.Average(c => c.ServiceTime);
        r.AverageTimeInSystem = done.Average(c => c.TurnaroundTime);
        r.AverageWaitingTime = done.Average(c => c.WaitingTime);
        r.AverageResponseTime = done.Average(c => c.ResponseTime);
        r.PriorityStats = done.GroupBy(c => c.Priority).OrderBy(g => g.Key).Select(g => new PriorityStat(
            g.Key, g.Count(), g.Average(c => c.TurnaroundTime), g.Average(c => c.WaitingTime),
            g.Average(c => c.ResponseTime), g.Average(c => c.ServiceTime),
            g.Where(c => c.Id != 1).Select(c => c.InterArrivalTime).DefaultIfEmpty(0).Average())).ToList();
    }
}
