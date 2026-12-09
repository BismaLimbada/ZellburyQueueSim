namespace ZellburyQueueSim.Services;

/// <summary>
/// Random numbers for the simulator: the built-in random function (System.Random).
/// U = a uniform number strictly between 0 and 1. Every run creates a new generator, so repeated runs with the same
/// settings give different results. (A seed can be passed only by the self-test, to prove that the same seed repeats a run.)
/// </summary>
public class SimpleRandom
{
    private readonly Random _rng;

    public SimpleRandom() => _rng = new Random();
    public SimpleRandom(int seed) => _rng = new Random(seed);

    /// <summary>Next U in (0,1] (1 - NextDouble(), so ln(U) is always defined).</summary>
    public double NextUniform() => 1.0 - _rng.NextDouble();

    /// <summary>Exponential variate, course formula X = -ln(U)/rate.</summary>
    public double NextExponential(double rate) => -Math.Log(NextUniform()) / rate;

    /// <summary>
    /// Empirical inverse transform with linear interpolation, exactly as in the course notes.
    /// Sorted data x_1 &lt;= ... &lt;= x_n (x_0 = 0), each interval has probability 1/n:
    ///   a_i = (x_i - x_{i-1}) / (1/n),   X = x_{i-1} + a_i (R - (i-1)/n)  for (i-1)/n &lt; R &lt;= i/n.
    /// </summary>
    public static double EmpiricalInverse(IReadOnlyList<double> sorted, double r)
    {
        int n = sorted.Count;
        int i = (int)Math.Ceiling(r * n);
        if (i < 1) i = 1; if (i > n) i = n;
        double prev = i == 1 ? 0 : sorted[i - 2];
        double ai = (sorted[i - 1] - prev) / (1.0 / n);
        return prev + ai * (r - (i - 1.0) / n);
    }

    public double NextEmpirical(IReadOnlyList<double> sorted) => EmpiricalInverse(sorted, NextUniform());
}
