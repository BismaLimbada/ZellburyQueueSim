"""Independent Python check of the course examples (does not use the C# code).
Run:  python3 tools/verify_course_examples.py      (the C# side: dotnet run -- --selftest)"""
import math

def erlang(l, mu, c):
    a = l / mu; rho = a / c
    s = sum(a**n / math.factorial(n) for n in range(c))
    t = a**c / (math.factorial(c) * (1 - rho))
    p0 = 1 / (s + t)
    return p0, p0 * t, p0 * a**c * rho / (math.factorial(c) * (1 - rho)**2)

def simulate(jobs, c, preemptive):
    """jobs = [(arrival, service, priority)]; time-stepped in 0.01 units is avoided: event-based, integer-safe."""
    n = len(jobs); rem = [j[1] for j in jobs]; first = [None]*n; end = [None]*n
    srv = [None]*c; t = 0.0; done = 0
    def key(i): return (jobs[i][2] if preemptive else 0, jobs[i][0], i)
    while done < n:
        waiting = [i for i in range(n) if jobs[i][0] <= t and end[i] is None and i not in srv]
        for i in sorted(waiting, key=key):
            if None in srv:
                srv[srv.index(None)] = i
            elif preemptive:
                v = max(range(c), key=lambda s: (jobs[srv[s]][2], -s))
                if jobs[i][2] < jobs[srv[v]][2]: srv[v] = i
            if i in srv and first[i] is None: first[i] = t
        # advance to next event
        run = [i for i in srv if i is not None]
        nxt = [t + rem[i] for i in run] + [j[0] for k, j in enumerate(jobs) if j[0] > t]
        t2 = min(nxt)
        for i in run: rem[i] -= t2 - t
        t = t2
        for s in range(c):
            i = srv[s]
            if i is not None and rem[i] <= 1e-9: end[i] = t; srv[s] = None; done += 1
    ta = [end[i] - jobs[i][0] for i in range(n)]
    wt = [ta[i] - jobs[i][1] for i in range(n)]
    rs = [first[i] - jobs[i][0] for i in range(n)]
    m = lambda x: sum(x) / len(x)
    return m(ta), m(wt), m(rs)

ok = True
def chk(name, got, exp, tol=0.01):
    global ok
    good = abs(got - exp) <= tol; ok &= good
    print("PASS" if good else "FAIL", name, round(got, 4), exp)

arr = [0, 5, 7, 8, 9, 16, 20]; svc = [11, 12, 9, 14, 20, 12, 20]; pri = [2, 2, 1, 2, 3, 2, 3]
jobs = list(zip(arr, svc, pri))
for c, e in ((1, (40.429, 26.429, 25.143)), (2, (22.0, 8.0, 6.714))):
    r = simulate(jobs, c, True)
    for nme, g, x in zip(("TA", "WT", "RES"), r, e): chk(f"priority M/M/{c} {nme}", g, x, 0.001)
f1 = simulate([(a, s, 1) for a, s in zip([0,3,5,8,12,16,19,24], [16,7,8,9,10,13,14,7])], 1, False)
chk("FIFO M/M/1 TA", f1[0], 37.125); chk("FIFO M/M/1 WT", f1[1], 26.625)
f2 = simulate([(a, s, 1) for a, s in zip([0,6,9,13,15,18,23,28], [22,8,18,5,17,3,2,3])], 2, False)
chk("FIFO M/M/2 TA", f2[0], 17.375); chk("FIFO M/M/2 WT", f2[1], 7.625); chk("FIFO M/M/2 RES", f2[2], 7.625)
chk("M/M/1 rho=.8 Lq", 0.8**2 / 0.2, 3.2)
p0, pw, lq = erlang(1/5, 1/12, 3); cs2 = 9 / 144
chk("M/G/3 Lq", lq * (1 + cs2) / 2, 1.375, 0.005); chk("M/G/3 W", lq / 0.2 * (1 + cs2) / 2 + 12, 18.88, 0.01)
p0, pw, lq = erlang(1/7.5, 1/15, 3)
chk("G/G/3 Lq", lq * (40 / 56.25 + (100/12) / 225) / 2, 0.33, 0.005)
print("ALL OK" if ok else "SOME FAILED"); raise SystemExit(0 if ok else 1)
