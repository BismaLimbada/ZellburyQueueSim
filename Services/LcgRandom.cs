namespace ZellburyQueueSim.Services;

/// <summary>
/// Linear Congruential Generator (course notes):  x_i = (a x_{i-1} + b) mod m,   U_i = x_i / m.
/// The constants are fixed (m = 2^31, a = 1103515245, b = 12345); no seed is ever asked from the user.
/// Every simulation run creates a new generator with an automatic starting value x0 taken from the system clock
/// and scrambled by the LCG itself (see <see cref="AutoSeed"/>); nothing else (no System.Random) is used.
/// The seed is never asked for, shown on a page or written to the CSV.
/// They satisfy the Hull-Dobell full-period conditions (b odd, a-1 divisible by 4, m a power of 2).
/// U is taken as (x + 0.5)/m so it lies strictly inside (0,1) and ln(U) is always finite.
/// </summary>
public class LcgRandom
{
    public const long M = 2147483648L;      // 2^31
    public const long A = 1103515245L;
    public const long B = 12345L;

    private readonly long _m, _a, _b;
    private long _x;

    private static long _runCounter;

    /// <summary>
    /// Automatic per-run seed: clock ticks mixed with a run counter (so two runs in the same clock tick still differ),
    /// then 12 LCG steps to scramble it. Seeds are therefore scattered over the whole period of the generator,
    /// so the streams of different runs do not overlap.
    /// </summary>
    private static long AutoSeed()
    {
        long n = Interlocked.Increment(ref _runCounter);
        long x = (DateTime.UtcNow.Ticks ^ (n * 2654435761L)) % M;
        for (int i = 0; i < 12; i++) x = (A * x + B) % M;
        return x;
    }

    /// <summary>New generator with an automatic seed (a different one every run).</summary>
    public LcgRandom() : this(AutoSeed()) { }
    /// <summary>Generator with the given seed, reduced modulo m (used by the self-test to check that the same seed gives the same run).</summary>
    public LcgRandom(long seed) : this(M, A, B, ((seed % M) + M) % M) { }
    public LcgRandom(long m, long a, long b, long x0) { _m = m; _a = a; _b = b; _x = x0; }

    /// <summary>Next integer x_i of the sequence.</summary>
    public long NextInt() { _x = (_a * _x + _b) % _m; return _x; }

    /// <summary>Next U in (0,1).</summary>
    public double NextUniform() => (NextInt() + 0.5) / _m;

    /// <summary>Next 5-digit random number 0..99999 = floor(U x 100000), used to look up the cumulative Poisson table.</summary>
    public int NextFiveDigit() => (int)Math.Floor(NextUniform() * 100000);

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
