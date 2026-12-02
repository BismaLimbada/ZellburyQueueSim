using ZellburyQueueSim.Models;

namespace ZellburyQueueSim.Queueing;

/// <summary>
/// M/G/c. c = 1: Pollaczek-Khinchine, Lq = (lambda^2 sigma_s^2 + rho^2) / (2 (1-rho)).
/// c &gt; 1 (course approximation): Wq = Wq(M/M/c) x (1 + Cs^2)/2, Cs^2 = sigma_s^2 mu^2.
/// Then W = Wq + 1/mu, L = lambda W, Lq = lambda Wq.
/// </summary>
public static class MGcModel
{
    public static TheoreticalResult Compute(double lambda, double mu, int c, double serviceVariance)
    {
        double cs2 = mu > 0 ? serviceVariance * mu * mu : 0;
        double rho = mu > 0 && c > 0 ? lambda / (c * mu) : double.PositiveInfinity;
        var r = new TheoreticalResult
        {
            Model = $"M/G/{c}", Servers = c, Lambda = lambda, Mu = mu, Rho = rho, IsStable = rho < 1,
            ServiceMean = mu > 0 ? 1 / mu : 0, ServiceVariance = serviceVariance, Ca2 = 1, Cs2 = cs2
        };
        if (!r.IsStable || lambda <= 0) return r;
        var (p0, pw, lqmm) = MMcModel.ErlangC(lambda, mu, c);
        r.P0 = p0; r.PWait = pw;
        if (c == 1)
            r.Lq = (lambda * lambda * serviceVariance + rho * rho) / (2 * (1 - rho));
        else
            r.Lq = lqmm * (1 + cs2) / 2;
        r.Wq = r.Lq / lambda; r.W = r.Wq + 1 / mu; r.L = lambda * r.W;
        return r;
    }
}
