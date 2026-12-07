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

    public static double StdDev(IReadOnlyList<double> data) => Math.Sqrt(Variance(data));

    private static readonly double[] T975 =
    {
        12.706, 4.303, 3.182, 2.776, 2.571, 2.447, 2.365, 2.306, 2.262, 2.228, 2.201, 2.179, 2.160, 2.145, 2.131,
        2.120, 2.110, 2.101, 2.093, 2.086, 2.080, 2.074, 2.069, 2.064, 2.060, 2.056, 2.052, 2.048, 2.045, 2.042
    };

    /// <summary>Two-sided 95% critical value t(0.975, df): exact table for df 1..30, Cornish-Fisher series above.</summary>
    public static double TCritical95(int df)
    {
        if (df < 1) return double.NaN;
        if (df <= 30) return T975[df - 1];
        const double z = 1.959964;
        return z + (z * z * z + z) / (4.0 * df) + (5 * Math.Pow(z, 5) + 16 * z * z * z + 3 * z) / (96.0 * df * df);
    }

    /// <summary>Half-width of the 95% confidence interval of the mean: t(0.975, n-1) x s / sqrt(n).</summary>
    public static double CiHalfWidth95(IReadOnlyList<double> data) =>
        data.Count < 2 ? double.NaN : TCritical95(data.Count - 1) * StdDev(data) / Math.Sqrt(data.Count);
}
