using ZellburyQueueSim.Models;

namespace ZellburyQueueSim.Queueing;

/// <summary>
/// G/G/c. c = 1 (course): Lq = rho^2 (1+Cs^2)(Ca^2 + rho^2 Cs^2) / [2 (1-rho)(1 + rho^2 Cs^2)].
/// c &gt; 1 (Whitt approximation, course): Wq = Wq(M/M/c) x (Ca^2 + Cs^2)/2.
/// Ca^2 = Var(inter-arrival) lambda^2,  Cs^2 = Var(service) mu^2.
/// </summary>
public static class GGcModel
{
    public static TheoreticalResult Compute(double lambda, double mu, int c, double ca2, double cs2)
    {
        double rho = mu > 0 && c > 0 ? lambda / (c * mu) : double.PositiveInfinity;
        var r = new TheoreticalResult
        {
            Model = $"G/G/{c}", Servers = c, Lambda = lambda, Mu = mu, Rho = rho, IsStable = rho < 1,
            ServiceMean = mu > 0 ? 1 / mu : 0, ServiceVariance = mu > 0 ? cs2 / (mu * mu) : 0, Ca2 = ca2, Cs2 = cs2
        };
        if (!r.IsStable || lambda <= 0) return r;
        var (p0, pw, lqmm) = MMcModel.ErlangC(lambda, mu, c);
        r.P0 = p0; r.PWait = pw;
        if (c == 1)
        {
            double rho2 = rho * rho;
            r.Lq = rho2 * (1 + cs2) * (ca2 + rho2 * cs2) / (2 * (1 - rho) * (1 + rho2 * cs2));
        }
        else
            r.Lq = lqmm * (ca2 + cs2) / 2;
        r.Wq = r.Lq / lambda; r.W = r.Wq + 1 / mu; r.L = lambda * r.W;
        return r;
    }
}
