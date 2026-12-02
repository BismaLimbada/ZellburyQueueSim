namespace ZellburyQueueSim.Models;

/// <summary>Steady-state results of an M/M/c, M/G/c or G/G/c model (c = 1 gives the single-server formulas).</summary>
public class TheoreticalResult
{
    public string Model { get; set; } = "";
    public int Servers { get; set; } = 1;
    public double Lambda { get; set; }
    public double Mu { get; set; }
    public double ServiceMean { get; set; }
    public double ServiceVariance { get; set; }
    public double Ca2 { get; set; }
    public double Cs2 { get; set; }

    /// <summary>rho = lambda / (c x mu).</summary>
    public double Rho { get; set; }
    public bool IsStable { get; set; }

    /// <summary>Probability the system is empty (Erlang-C P0).</summary>
    public double? P0 { get; set; }
    /// <summary>Probability an arriving customer must wait (all servers busy).</summary>
    public double? PWait { get; set; }
    /// <summary>Fraction of server time that is idle = 1 - rho.</summary>
    public double? IdleFraction => IsStable ? 1 - Rho : null;

    public double L { get; set; }
    public double Lq { get; set; }
    public double W { get; set; }
    public double Wq { get; set; }
}
