using ZellburyQueueSim.Models;

namespace ZellburyQueueSim.Services;

/// <summary>Estimated parameters of one counter (or one hour block of it), all from the recorded rows.</summary>
public record CounterEstimate(
    int N, int GapCount, double Lambda, double Mu, double MeanGap, double MeanService,
    double VarGap, double VarService, double Ca2, double Cs2,
    List<double> SortedGaps, List<double> SortedService)
{
    /// <summary>Offered load per single server, lambda/mu.</summary>
    public double Rho1 => Mu > 0 ? Lambda / Mu : double.PositiveInfinity;
}

/// <summary>
/// The one complete dataset collected by Group 11 at the Zellbury outlet (Lucky One Mall, Karachi):
/// 80 female + 70 male customers in four time frames, exactly as in Zellbury_Data.pdf:
/// 11:00-12:00, 13:00-14:00, 15:30-16:20 and 16:20-17:20. Columns are clock times:
///   Arrival       = customer joins the checkout queue
///   Service Start = billing begins
///   Exit          = billing ends
/// Times are stored as minutes since midnight; ToClock() turns them back into HH:mm.
/// Inter-arrival time (teacher convention): the first arrival of every time frame has inter-arrival time 0 and is
/// counted like any other value, so there are as many inter-arrival times as customers (80 female, 70 male).
/// No gap is ever measured across two time frames (for example 16:17 to 16:30 is not a gap).
/// </summary>
public class ZellburyDataService
{
    /// <summary>The four time frames of the data PDF, in order.</summary>
    public static readonly string[] FrameLabels = { "11:00-12:00", "13:00-14:00", "15:30-16:20", "16:20-17:20" };
    /// <summary>Number of rows (customers) in each time frame, female and male.</summary>
    private static readonly int[] FemaleFrameRows = { 16, 23, 19, 22 };
    private static readonly int[] MaleFrameRows = { 14, 24, 12, 20 };

    /// <summary>True when the (1-based) customer number is the first arrival of a time frame.</summary>
    private static bool IsFrameStart(CounterType counter, int id)
    {
        int row = 0;
        foreach (var n in counter == CounterType.FemaleCounter ? FemaleFrameRows : MaleFrameRows)
        {
            if (id - 1 == row) return true;
            row += n;
        }
        return false;
    }

    private static readonly (string A, string S, string E)[] FemaleRaw =
    {
        ("11:05","11:05","11:06"),
        ("11:08","11:08","11:11"),
        ("11:11","11:11","11:15"),
        ("11:14","11:15","11:16"),
        ("11:17","11:17","11:21"),
        ("11:25","11:25","11:27"),
        ("11:32","11:32","11:37"),
        ("11:33","11:37","11:37"),
        ("11:34","11:37","11:37"),
        ("11:34","11:37","11:39"),
        ("11:36","11:39","11:41"),
        ("11:38","11:41","11:42"),
        ("11:41","11:42","11:45"),
        ("11:45","11:45","11:47"),
        ("11:53","11:53","11:55"),
        ("11:59","11:59","12:00"),
        ("13:03","13:03","13:05"),
        ("13:07","13:07","13:09"),
        ("13:09","13:09","13:10"),
        ("13:09","13:10","13:14"),
        ("13:10","13:14","13:15"),
        ("13:11","13:15","13:20"),
        ("13:13","13:20","13:22"),
        ("13:17","13:22","13:25"),
        ("13:20","13:25","13:26"),
        ("13:23","13:26","13:28"),
        ("13:25","13:28","13:30"),
        ("13:28","13:30","13:33"),
        ("13:31","13:33","13:33"),
        ("13:36","13:36","13:39"),
        ("13:38","13:39","13:40"),
        ("13:41","13:41","13:44"),
        ("13:45","13:45","13:46"),
        ("13:46","13:46","13:49"),
        ("13:49","13:49","13:51"),
        ("13:53","13:53","13:57"),
        ("13:57","13:57","14:00"),
        ("13:57","14:00","14:01"),
        ("13:59","14:01","14:04"),
        ("15:33","15:33","15:34"),
        ("15:36","15:36","15:38"),
        ("15:39","15:39","15:41"),
        ("15:40","15:41","15:42"),
        ("15:44","15:44","15:46"),
        ("15:46","15:46","15:46"),
        ("15:51","15:51","15:56"),
        ("15:51","15:56","15:59"),
        ("15:54","15:59","16:02"),
        ("15:54","16:02","16:02"),
        ("15:56","16:02","16:03"),
        ("15:58","16:03","16:05"),
        ("16:02","16:05","16:05"),
        ("16:03","16:05","16:08"),
        ("16:06","16:08","16:09"),
        ("16:08","16:09","16:10"),
        ("16:08","16:10","16:12"),
        ("16:13","16:13","16:15"),
        ("16:17","16:17","16:18"),
        ("16:30","16:30","16:31"),
        ("16:32","16:32","16:36"),
        ("16:37","16:37","16:38"),
        ("16:38","16:38","16:39"),
        ("16:38","16:39","16:44"),
        ("16:39","16:44","16:44"),
        ("16:42","16:44","16:45"),
        ("16:43","16:45","16:46"),
        ("16:46","16:46","16:49"),
        ("16:46","16:49","16:51"),
        ("16:50","16:51","16:53"),
        ("16:55","16:55","16:57"),
        ("16:57","16:57","16:59"),
        ("16:59","16:59","17:01"),
        ("17:02","17:02","17:06"),
        ("17:03","17:06","17:08"),
        ("17:04","17:08","17:08"),
        ("17:06","17:08","17:09"),
        ("17:10","17:10","17:13"),
        ("17:12","17:13","17:15"),
        ("17:13","17:15","17:15"),
        ("17:14","17:15","17:16"),
    };

    private static readonly (string A, string S, string E)[] MaleRaw =
    {
        ("11:04","11:04","11:05"),
        ("11:11","11:11","11:13"),
        ("11:16","11:16","11:18"),
        ("11:20","11:20","11:21"),
        ("11:24","11:24","11:25"),
        ("11:29","11:29","11:31"),
        ("11:37","11:37","11:39"),
        ("11:37","11:39","11:39"),
        ("11:38","11:39","11:40"),
        ("11:42","11:42","11:43"),
        ("11:48","11:48","11:50"),
        ("11:52","11:52","11:54"),
        ("11:52","11:54","11:56"),
        ("11:58","11:58","12:00"),
        ("13:01","13:01","13:02"),
        ("13:08","13:08","13:10"),
        ("13:09","13:10","13:11"),
        ("13:12","13:12","13:13"),
        ("13:12","13:13","13:14"),
        ("13:15","13:15","13:15"),
        ("13:19","13:19","13:21"),
        ("13:19","13:21","13:23"),
        ("13:24","13:24","13:26"),
        ("13:30","13:30","13:32"),
        ("13:36","13:36","13:37"),
        ("13:37","13:37","13:40"),
        ("13:38","13:40","13:40"),
        ("13:38","13:40","13:42"),
        ("13:40","13:42","13:44"),
        ("13:41","13:44","13:45"),
        ("13:44","13:45","13:47"),
        ("13:45","13:47","13:49"),
        ("13:48","13:49","13:51"),
        ("13:50","13:51","13:52"),
        ("13:51","13:52","13:54"),
        ("13:56","13:56","13:57"),
        ("13:57","13:57","13:59"),
        ("13:58","13:59","14:01"),
        ("15:36","15:36","15:36"),
        ("15:46","15:46","15:49"),
        ("15:50","15:50","15:52"),
        ("15:54","15:54","15:55"),
        ("15:54","15:55","15:56"),
        ("15:59","15:59","15:59"),
        ("16:02","16:02","16:04"),
        ("16:09","16:09","16:10"),
        ("16:16","16:16","16:19"),
        ("16:19","16:19","16:21"),
        ("16:19","16:21","16:21"),
        ("16:19","16:21","16:23"),
        ("16:27","16:27","16:28"),
        ("16:30","16:30","16:31"),
        ("16:40","16:40","16:42"),
        ("16:41","16:42","16:43"),
        ("16:42","16:43","16:45"),
        ("16:45","16:45","16:47"),
        ("16:45","16:47","16:49"),
        ("16:50","16:50","16:53"),
        ("16:50","16:53","16:54"),
        ("16:54","16:54","16:55"),
        ("16:55","16:55","16:58"),
        ("16:58","16:58","16:58"),
        ("17:01","17:01","17:03"),
        ("17:02","17:03","17:05"),
        ("17:09","17:09","17:11"),
        ("17:15","17:15","17:16"),
        ("17:19","17:19","17:19"),
        ("17:19","17:19","17:21"),
        ("17:19","17:21","17:22"),
        ("17:21","17:22","17:23"),
    };

    private static double Parse(string hhmm) => int.Parse(hhmm[..2]) * 60 + int.Parse(hhmm[3..]);

    private static (string A, string S, string E)[] RawFor(CounterType c) =>
        c == CounterType.FemaleCounter ? FemaleRaw : MaleRaw;

    public static string ToClock(double minutes)
    {
        int m = (int)Math.Round(minutes);
        return $"{m / 60 % 24:00}:{m % 60:00}";
    }

    public string GetCounterLabel(CounterType counter) =>
        counter == CounterType.FemaleCounter ? "Female Counter (Women's Section)" : "Male Counter (Men's Section)";

    /// <summary>Recorded customers (times in minutes since midnight). InterArrivalTime is the gap to the previous
    /// arrival in the same time frame; the first customer of every time frame has InterArrivalTime = 0 (teacher convention).</summary>
    public List<Customer> GetRecordedCustomers(CounterType counter, int? hour = null)
    {
        var raw = RawFor(counter);
        var list = new List<Customer>();
        double prev = double.NaN;
        for (int i = 0; i < raw.Length; i++)
        {
            double a = Parse(raw[i].A), s = Parse(raw[i].S), e = Parse(raw[i].E);
            if (hour is not null && (int)(a / 60) != hour) continue;
            double gap = (IsFrameStart(counter, i + 1) || double.IsNaN(prev)) ? 0 : a - prev;
            list.Add(new Customer
            {
                Id = i + 1, ArrivalTime = a, InterArrivalTime = gap, ServiceStartTime = s,
                ServiceTime = e - s, ServiceEndTime = e, IsCompleted = true,
                Segments = new() { new Segment(1, s, e) }
            });
            prev = a;
        }
        return list;
    }

    /// <summary>All inter-arrival times (teacher convention): one per customer, 0 for the first arrival of each time frame.</summary>
    public List<double> GetInterArrivalTimes(CounterType counter, int? hour = null) =>
        GetRecordedCustomers(counter, hour).Select(r => r.InterArrivalTime).ToList();

    /// <summary>All estimates (lambda, mu, Ca2, Cs2 and the sorted samples) from every row of the counter / hour block.</summary>
    public CounterEstimate GetEstimate(CounterType counter, int? hour = null)
    {
        var rows = GetRecordedCustomers(counter, hour);
        var gaps = GetInterArrivalTimes(counter, hour);
        var svc = rows.Select(r => r.ServiceTime).ToList();
        double mg = StatisticsService.Mean(gaps), ms = StatisticsService.Mean(svc);
        double vg = StatisticsService.Variance(gaps), vs = StatisticsService.Variance(svc);
        return new CounterEstimate(
            rows.Count, gaps.Count,
            mg > 0 ? 1 / mg : 0, ms > 0 ? 1 / ms : 0, mg, ms, vg, vs,
            mg > 0 ? vg / (mg * mg) : 0, ms > 0 ? vs / (ms * ms) : 0,
            gaps.OrderBy(x => x).ToList(), svc.OrderBy(x => x).ToList());
    }

    /// <summary>Total observed time: for every time frame, last exit minus first arrival, summed.</summary>
    public double GetObservedTime(CounterType counter, int? hour = null)
    {
        var rows = GetRecordedCustomers(counter, hour);
        double total = 0, start = 0, end = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            if (IsFrameStart(counter, rows[i].Id))
            {
                total += end - start;
                start = rows[i].ArrivalTime; end = rows[i].ServiceEndTime;
            }
            end = Math.Max(end, rows[i].ServiceEndTime);
        }
        return total + (end - start);
    }

    /// <summary>Real observed performance straight from the timestamps (no model assumptions).</summary>
    public (double Wq, double Service, double W, double Lq, double Utilization, int N) GetObserved(CounterType counter, int? hour = null)
    {
        var rows = GetRecordedCustomers(counter, hour);
        if (rows.Count == 0) return (0, 0, 0, 0, 0, 0);
        double t = Math.Max(GetObservedTime(counter, hour), 1e-9);
        double wq = rows.Average(r => r.WaitingTime);
        return (wq, rows.Average(r => r.ServiceTime), rows.Average(r => r.TimeInSystem),
                rows.Sum(r => r.WaitingTime) / t, rows.Sum(r => r.ServiceTime) / t, rows.Count);
    }

    public double GetGroundTruthUtilization(CounterType c, int? hour = null) => GetObserved(c, hour).Utilization;
    public double GetGroundTruthAverageWait(CounterType c, int? hour = null) => GetObserved(c, hour).Wq;

    /// <summary>Data checks shown on the Home page. Nothing is dropped or corrected; the data is used as recorded.</summary>
    public List<DataIssue> GetIssues(CounterType counter, int? hour = null)
    {
        var issues = new List<DataIssue>();
        var rows = GetRecordedCustomers(counter, hour);
        foreach (var c in rows)
        {
            if (c.ServiceStartTime < c.ArrivalTime)
                issues.Add(new DataIssue(IssueSeverity.Error, c.Id, $"Service Start {ToClock(c.ServiceStartTime)} is before Arrival {ToClock(c.ArrivalTime)}."));
            if (c.ServiceEndTime < c.ServiceStartTime)
                issues.Add(new DataIssue(IssueSeverity.Error, c.Id, $"Exit {ToClock(c.ServiceEndTime)} is before Service Start {ToClock(c.ServiceStartTime)}."));
        }
        var byStart = rows.OrderBy(c => c.ServiceStartTime).ThenBy(c => c.ServiceEndTime).ThenBy(c => c.Id).ToList();
        for (int k = 1; k < byStart.Count; k++)
        {
            var p = byStart[k - 1]; var cur = byStart[k];
            if (cur.ServiceStartTime < p.ServiceEndTime)
                issues.Add(new DataIssue(IssueSeverity.Warning, cur.Id,
                    $"Service starts {ToClock(cur.ServiceStartTime)} before customer {p.Id} finished at {ToClock(p.ServiceEndTime)} (one cashier, overlapping services)."));
            else if (cur.ServiceStartTime > p.ServiceEndTime)
            {
                var w = byStart.Skip(k).FirstOrDefault(c => c.ArrivalTime <= p.ServiceEndTime);
                if (w is not null)
                    issues.Add(new DataIssue(IssueSeverity.Warning, w.Id,
                        $"Cashier idle {ToClock(p.ServiceEndTime)}-{ToClock(cur.ServiceStartTime)} although customer {w.Id} (arrived {ToClock(w.ArrivalTime)}) was waiting; a later arrival was served first. Recorded value kept.",
                        DataIssueCodes.IdleWhileWaiting));
            }
        }
        int zero = rows.Count(c => c.ServiceTime == 0);
        if (zero > 0)
            issues.Add(new DataIssue(IssueSeverity.Info, null, $"{zero} customer(s) have Service Start = Exit (under one minute; times are whole minutes)."));
        if (issues.All(i => i.Severity == IssueSeverity.Info))
            issues.Insert(0, new DataIssue(IssueSeverity.Info, null, "Arrival <= Service Start <= Exit holds for every row."));
        return issues;
    }
}
