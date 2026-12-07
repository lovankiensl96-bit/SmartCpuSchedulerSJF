namespace SmartCpuScheduler;

public class Proc
{
    public int Id { get; set; }
    public int Arrival { get; set; }
    public int Burst { get; set; } = 1;
}

public record Segment(int Pid, int Start, int End);   

public record ProcResult(int Id, int Arrival, int Burst, int Completion,
                         int Turnaround, int Waiting, int Response);

public record SimResult(List<Segment> Gantt, List<ProcResult> Table)
{
    public double AvgWaiting => Table.Count == 0 ? 0 : Table.Average(r => r.Waiting);
    public double AvgTurnaround => Table.Count == 0 ? 0 : Table.Average(r => r.Turnaround);
    public double AvgResponse => Table.Count == 0 ? 0 : Table.Average(r => r.Response);
    
    public int ContextSwitches => Math.Max(0, Gantt.Count(x => x.Pid != -1) - 1);
    public int Makespan => Gantt.Count == 0 ? 0 : Gantt[^1].End;
    public double CpuUtilization
    {
        get
        {
            int total = Gantt.Count == 0 ? 0 : Gantt[^1].End;
            int busy = Gantt.Where(s => s.Pid != -1).Sum(s => s.End - s.Start);
            return total == 0 ? 0 : 100.0 * busy / total;
        }
    }
}

public static class Scheduler
{
    private class State
    {
        public Proc P = null!;
        public int Start = -1;       
        public int Completion = -1;
    }

    public static SimResult Run(IEnumerable<Proc> input)
    {
        var ps = input.Select(p => new State { P = p }).ToList();
        var gantt = new List<Segment>();
        int t = 0, done = 0;

        while (done < ps.Count)
        {
            var ready = ps.Where(s => s.Completion < 0 && s.P.Arrival <= t).ToList();
            if (ready.Count == 0)
            {
                
                int jump = ps.Where(s => s.Completion < 0).Min(s => s.P.Arrival);
                gantt.Add(new Segment(-1, t, jump));
                t = jump;
                continue;
            }

            var pick = ready.OrderBy(s => s.P.Burst).ThenBy(s => s.P.Arrival).ThenBy(s => s.P.Id).First();
            pick.Start = t;
            t += pick.P.Burst;
            pick.Completion = t;
            done++;
            gantt.Add(new Segment(pick.P.Id, pick.Start, t));
        }

        var table = ps.OrderBy(s => s.P.Id).Select(s =>
        {
            int tat = s.Completion - s.P.Arrival;
            return new ProcResult(s.P.Id, s.P.Arrival, s.P.Burst, s.Completion,
                                  tat, tat - s.P.Burst, s.Start - s.P.Arrival);
        }).ToList();

        return new SimResult(gantt, table);
    }


    static SimResult Build(List<Proc> ps, List<Segment> gantt, Dictionary<Proc, int> first, Dictionary<Proc, int> done)
    {
        var table = ps.OrderBy(p => p.Id).Select(p =>
        {
            int c = done[p], tat = c - p.Arrival;
            return new ProcResult(p.Id, p.Arrival, p.Burst, c, tat, tat - p.Burst, first[p] - p.Arrival);
        }).ToList();
        return new SimResult(gantt, table);
    }

 
    static void AddSeg(List<Segment> g, int pid, int start, int end)
    {
        if (end <= start) return;
        if (g.Count > 0 && g[^1].Pid == pid && g[^1].End == start)
            g[^1] = new Segment(pid, g[^1].Start, end);
        else g.Add(new Segment(pid, start, end));
    }

    
    public static SimResult RunFcfs(IEnumerable<Proc> input)
    {
        var list = input.OrderBy(p => p.Arrival).ThenBy(p => p.Id).ToList();
        var gantt = new List<Segment>();
        var first = new Dictionary<Proc, int>();
        var done = new Dictionary<Proc, int>();
        int t = 0;
        foreach (var p in list)
        {
            if (t < p.Arrival) { AddSeg(gantt, -1, t, p.Arrival); t = p.Arrival; }
            first[p] = t;
            AddSeg(gantt, p.Id, t, t + p.Burst);
            t += p.Burst;
            done[p] = t;
        }
        return Build(list, gantt, first, done);
    }

    
    public static SimResult RunSrtf(IEnumerable<Proc> input)
    {
        var list = input.ToList();
        var rem = list.ToDictionary(p => p, p => p.Burst);
        var first = new Dictionary<Proc, int>();
        var done = new Dictionary<Proc, int>();
        var gantt = new List<Segment>();
        int t = 0, left = list.Count;
        Proc? cur = null;

        while (left > 0)
        {
            Proc? pick = null;
            foreach (var p in list)
            {
                if (rem[p] <= 0 || p.Arrival > t) continue;
                if (pick == null) { pick = p; continue; }
                var a = (rem[p], p == cur ? 0 : 1, p.Arrival, p.Id);
                var b = (rem[pick], pick == cur ? 0 : 1, pick.Arrival, pick.Id);
                if (a.CompareTo(b) < 0) pick = p;
            }

            if (pick == null)
            {
                int next = list.Where(p => rem[p] > 0).Min(p => p.Arrival);
                AddSeg(gantt, -1, t, next);
                t = next; cur = null;
                continue;
            }

            if (!first.ContainsKey(pick)) first[pick] = t;
           
            int nextArrival = int.MaxValue;
            foreach (var p in list)
                if (rem[p] > 0 && p.Arrival > t && p.Arrival < nextArrival) nextArrival = p.Arrival;
            int run = nextArrival == int.MaxValue ? rem[pick] : Math.Min(rem[pick], nextArrival - t);

            AddSeg(gantt, pick.Id, t, t + run);
            t += run; rem[pick] -= run; cur = pick;
            if (rem[pick] == 0) { done[pick] = t; left--; }
        }
        return Build(list, gantt, first, done);
    }
}
