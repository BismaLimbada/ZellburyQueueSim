namespace ZellburyQueueSim.Services;

/// <summary>Mean and sample variance (divide by n - 1), used to estimate lambda, mu, Ca^2 and Cs^2 from the data.</summary>
public static class StatisticsService
{
    public static double Mean(IReadOnlyList<double> data) => data.Count == 0 ? 0 : data.Average();

    public static double Variance(IReadOnlyList<double> data)
    {
        if (data.Count < 2) return 0;
        double m = data.Average();
        return data.Sum(x => (x - m) * (x - m)) / (data.Count - 1);
    }
}
