# Zellbury Queue Simulation

Queueing calculator and discrete-event simulator for the Zellbury checkout counters
(CS-577 Modeling & Simulation, DCS-UOK, Group 11). Blazor Server, .NET 8.

## Run

```
dotnet build
dotnet run
```

Open the address printed in the terminal (for example http://localhost:5000).

## One-click launcher (Windows .exe)

Double-click `Build_EXE.bat` once (needs the .NET 8 SDK and internet the first time). It creates the folder `Zellbury_Simulator`;
inside it, double-clicking `ZellburyQueueSim.exe` starts the simulator and opens the browser by itself (no install needed on that PC).
Zip the whole `Zellbury_Simulator` folder to give it to someone else. `READ_ME_FIRST.txt` is copied into it.

## Check

```
dotnet run -- --selftest
python3 tools/verify_course_examples.py
```

## How the simulator generates a run (lookup-table logic)

Every press of Run uses the built-in random function (System.Random) to get U between
0 and 1. There is no seed box and no run-length input: the number of customers comes from the Poisson table. Running the
same settings again gives a different result.

**Inputs:** counter, model (M/M, M/G, G/G), servers, discipline, arrival rate lambda (0.01 - 50 per minute) and service rate mu (per minute, per server), as in the course queueing questions: rho = lambda / (c*mu). Mean inter-arrival time = 1/lambda, mean service time = 1/mu.

**Cumulative Poisson table (lookup table for inter-arrival time).** Mean m = 1/lambda = mean inter-arrival time (minutes).
P(x) = e^-m m^x / x!, CP(x) = sum P(0..x), x = 0,1,2,...
Rows are added while the cumulative probability is less than 1.0 (practically until CP reaches 0.99999). CP is shown with 5
decimals. The "cumulative lookup" column is 0.00000 in the first row and the previous CP + 0.00001 in every later row; row x
owns random numbers from its lookup value up to the next lookup (approximate-match lookup).

**Arrivals M/M and M/G.** One customer is generated per table row (no run length):
- Customer 1: inter-arrival = 0, arrival time = 0.
- Customer k > 1: draw U, look up inter-arrival minutes x = lookup(U, table), then arrival = previous arrival + x.
So inter-arrivals are discrete minutes from the Poisson lookup table and arrival times are cumulative sums.

**Arrivals G/G.** The same number of customers (table row count) is generated, but each inter-arrival gap is drawn from the
counter's empirical data (inverse transform, rescaled to 1/lambda).

**Service time and priority.** M: exponential service time X = ROUND(-(1/mu)*ln(U), 2), i.e. -mean*ln(U) with mean = 1/mu (rounded to 2 decimal places). G: empirical inverse transform rescaled to 1/mu, rounded to 2 decimal places. Priority 1/2/3 with probabilities 0.3/0.4/0.3.

## Data

`Services/ZellburyDataService.cs` holds the recorded data of Group 11 (source: Zellbury_Data.pdf): 80 female and 70 male customers
in four time frames: 11:00-12:00, 13:00-14:00, 15:30-16:20 and 16:20-17:20.

Inter-arrival time follows the teacher's convention: the first arrival of every time frame has inter-arrival time 0 and is counted,
so every customer has one inter-arrival time (80 female, 70 male) and no gap is measured between two frames
(for example 16:17 to 16:30 is not a gap). Estimates from all rows: female lambda = 0.4040 (mean gap 2.475 min), mu = 0.5096;
male lambda = 0.3365 (mean gap 2.971 min), mu = 0.6667. These means equal the means printed in the histogram files.

## History

The History tab records every run of the session (download as CSV, clear). Choose a configuration and its runs are shown side by side with mean, min and max.

## Simulator outputs

- **Performance measures** (four cards): average wait, server utilization, average queue length, average total time in system.
- **Graphs**: wait time per customer, turnaround time per customer, arrivals and inter-arrival time vs simulation time, queue length over time, plus the Gantt chart.
- **Event trace table**: one row per processed event (clock, event, state change, queue length, servers busy).
- **Replications**: "Run replications" repeats the chosen configuration n times (2 to 200, default 30), each run with fresh random numbers,
  and reports mean, standard deviation, 95% confidence interval (mean +/- t(0.975, n-1)*s/sqrt(n)), min, max and the theoretical value.
- **Average inter-arrival** = sum of inter-arrival times / n over all customers, including the first customer's 0. The Average row of the customer table equals its Sum row / n; the priority-wise average uses the same rule.
- **Server utilization table**: Busy time and Utilization = busy time / total time (total row = Σ busy / (c × total time)). This is the one measure that can be compared with the theoretical ρ = λ/(cμ) and the observed utilization.
- **Ca² / Cs² line**: shown only where the theoretical formula takes them as input: M/M none, M/G Cs² only, G/G both Ca² and Cs² (from the counter's data). For M the value 1 is built into the Erlang-C / Pollaczek-Khinchine formulas, so it is not displayed.
- The cumulative Poisson table used for the run is listed below the performance measures.
