# Zellbury Queue Simulation

Queueing calculator and discrete-event simulator for the Zellbury checkout counters
(CS-577 Modeling & Simulation, DCS-UOK, Group 11). Blazor Server, .NET 8.

## Run

```
dotnet build
dotnet run
```

Open the address printed in the terminal (for example http://localhost:5000).

## Check

```
dotnet run -- --selftest
python3 tools/verify_course_examples.py
```

## How the simulator generates a run

Every press of Run creates a new random-number generator (LCG with fixed m = 2^31, a = 1103515245, b = 12345,
U = (x + 0.5)/m) that starts from a new random seed. There is no seed box and no replication feature: running the same
settings again gives a different result. The automatic seed (system clock mixed with a run counter and scrambled by the LCG) is never displayed or exported.

**Inputs:** counter, model (M/M, M/G, G/G), servers, discipline, arrival rate lambda (0.01 - 50 per minute), service rate mu
and the run length in minutes (whole number, 1 - 600, default 60).

**Cumulative Poisson table (lookup table for arrivals per minute).** P(x) = e^-m m^x / x! with mean m = lambda (the arrival
RATE per minute, for example lambda = 0.2 when the mean gap is 5 min). Rows x = 0, 1, 2, ... are added until the cumulative
probability CP reaches 0.99999. CP is shown with 5 decimals. The "cumulative lookup" column is 0.00000 in the first row and
the previous CP + 0.00001 in every later row; row x owns the 5-digit random numbers from its lookup value to its CP.
Example, lambda = 0.2: CP = 0.81873, 0.98248, 0.99885, 0.99994, 1.00000; lookup = 0.00000, 0.81874, 0.98249, 0.99886, 0.99995.

**Arrivals M/M and M/G.** For each minute 0 .. run length - 1 one 5-digit random number (floor(U x 100000)) is drawn and the
number of arrivals x is read from the table. Each of these x customers arrives at a uniformly random point inside that minute (arrival = minute + U), which makes the arrivals a true Poisson process (Ca² = 1). The number of customers is therefore random. If nobody arrives within the run length, further minutes are drawn
until somebody does. At most 2000 customers are generated.

**Arrivals G/G.** Gaps are drawn from the counter's sorted data (empirical inverse transform, rescaled to 1/lambda) and added up
until the time reaches the run length. The first gap is the time of the first arrival, so the first arrival is random in every model (in M/M and M/G it is the first customer of the Poisson process). The Poisson table is shown for reference only.

**Service time and priority.** Service times are continuous (never rounded): M -> -ln(U)/mu, G -> empirical inverse transform rescaled to 1/mu. Priority 1/2/3 with
probabilities 0.3/0.4/0.3.

## Data

`Services/ZellburyDataService.cs` holds the recorded data of Group 11 (source: Zellbury_Data.pdf): 80 female and 70 male customers
in the sample windows 11:00-12:00, 13:00-14:00 and 15:30-17:20. Estimates from it: female lambda = 0.3649, mu = 0.5096;
male lambda = 0.3102, mu = 0.6667.

## History

The History tab records every run of the session (download as CSV, clear). Choose a configuration and its runs are shown side by side with mean, min and max.

## Simulator outputs

- **Performance measures** (four cards): average wait, server utilization, average queue length, average total time in system.
- **Event trace table**: one row per processed event (clock, event, state change, queue length, servers busy), as in the lecture notes.
- **Replications**: "Run replications" repeats the chosen configuration n times (2 to 200, default 30), each run with its own automatic seed,
  and reports mean, standard deviation, 95% confidence interval (mean ± t(0.975, n-1)·s/√n), min, max and the theoretical value for each measure.
  Every replication is also recorded in the Run History.
- The cumulative Poisson table is shown only for M arrivals (M/M and M/G); G/G arrivals do not use it.
