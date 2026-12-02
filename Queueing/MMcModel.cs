using ZellburyQueueSim.Models;

namespace ZellburyQueueSim.Queueing;

/// <summary>
/// M/M/c (Erlang-C), exactly as in the course notes:
///   rho = lambda/(c mu),  a = lambda/mu
///   P0  = 1 / [ sum_{n=0}^{c-1} a^n/n!  +  a^c / (c! (1-rho)) ]
///   P(wait) = P0 a^c / (c! (1-rho))
///   Lq = P0 a^c rho / (c! (1-rho)^2),  Wq = Lq/lambda,  W = Wq + 1/mu,  L = lambda W
/// For c = 1 this reduces to M/M/1: Lq = rho^2/(1-rho), P(wait) = rho.
/// </summary>
public static class MMcModel
{
    /// <summary>Returns P0, P(wait) and Lq of the M/M/c queue (the building block used by M/G/c and G/G/c).</summary>
    public static (double P0, double PWait, double Lq) ErlangC(double lambda, double mu, int c)
    {
        double a = lambda / mu, rho = a / c;
        double sum = 0, term = 1; // a^n / n!
        for (int n = 0; n < c; n++) { sum += term; term *= a / (n + 1); }
        // after the loop term = a^c / c!
        double tail = term / (1 - rho);
        double p0 = 1.0 / (sum + tail);
        double pWait = p0 * tail;
        double lq = p0 * term * rho / ((1 - rho) * (1 - rho));
        return (p0, pWait, lq);
    }

    public static TheoreticalResult Compute(double lambda, double mu, int c)
    {
        double rho = mu > 0 && c > 0 ? lambda / (c * mu) : double.PositiveInfinity;
        var r = new TheoreticalResult
        {
            Model = $"M/M/{c}", Servers = c, Lambda = lambda, Mu = mu, Rho = rho, IsStable = rho < 1,
            ServiceMean = mu > 0 ? 1 / mu : 0, ServiceVariance = mu > 0 ? 1 / (mu * mu) : 0, Ca2 = 1, Cs2 = 1
        };
        if (!r.IsStable || lambda <= 0) return r;
        var (p0, pw, lq) = ErlangC(lambda, mu, c);
        r.P0 = p0; r.PWait = pw; r.Lq = lq;
        r.Wq = lq / lambda; r.W = r.Wq + 1 / mu; r.L = lambda * r.W;
        return r;
    }
}
