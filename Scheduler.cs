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
}
