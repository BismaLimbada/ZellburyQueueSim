using ZellburyQueueSim.Models;

namespace ZellburyQueueSim.Queueing;

/// <summary>Picks the right model class from the Kendall letters used on the calculator and simulator pages.</summary>
public static class QueueCalculator
{
    /// <param name="arrivalG">false = M (Poisson arrivals), true = G.</param>
    /// <param name="serviceG">false = M (exponential service), true = G.</param>
    public static TheoreticalResult Compute(bool arrivalG, bool serviceG, int c, double lambda, double mu, double ca2, double cs2)
    {
        if (!arrivalG && !serviceG) return MMcModel.Compute(lambda, mu, c);
        if (!arrivalG) return MGcModel.Compute(lambda, mu, c, mu > 0 ? cs2 / (mu * mu) : 0);
        return GGcModel.Compute(lambda, mu, c, ca2, serviceG ? cs2 : 1);
    }
}
