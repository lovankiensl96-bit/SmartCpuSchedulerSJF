using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace SmartCpuScheduler;

static class Fx
{
    public static double Phase;     
    public static double Shimmer;  
}

static class Gfx
{
    const TextFormatFlags Mid = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;

    public static Font F(float size, FontStyle st = FontStyle.Regular) => new("Times New Roman", size, st);

    public static float EaseOut(double k)
    {
        k = Math.Clamp(k, 0, 1);
        return (float)(1 - Math.Pow(1 - k, 3));
    }

  
    public static Font Fit(Graphics g, string s, float size, FontStyle st, int maxW, float min = 9f)
    {
        var f = F(size, st);
        while (size > min && TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue), NP).Width > maxW)
        {
            f.Dispose(); size -= 0.5f; f = F(size, st);
        }
        return f;
    }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        rad = Math.Max(0.5f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2f));
        float d = rad * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Fill(this Graphics g, GraphicsPath p, Color c) { using var b = new SolidBrush(c); g.FillPath(b, p); }
    public static void FillR(this Graphics g, RectangleF r, Color c) { using var b = new SolidBrush(c); g.FillRectangle(b, r); }
    public static void Stroke(this Graphics g, GraphicsPath p, Color c, float w) { using var pen = new Pen(c, w); g.DrawPath(pen, p); }
    public static void Center(this Graphics g, string s, Font f, RectangleF r, Color c) =>
        TextRenderer.DrawText(g, s, f, Rectangle.Round(r), c, Mid);

    public static void Frame(Graphics g, Control ctl, Theme t, float rad, Color? tint = null, float tintH = 0, double mix = 0.9)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(t.Bg);
        float h = Card.BorderW / 2f, w = Card.BorderW + 1f, sh = 3f;  
        using (var sp = Round(new RectangleF(h + 1, h + sh, ctl.Width - w - 1, ctl.Height - w - sh), rad))
            g.Fill(sp, Color.FromArgb(22, 0, 0, 0));
        using var path = Round(new RectangleF(h, h, ctl.Width - w, ctl.Height - w - sh), rad);
        g.Fill(path, t.Surface);
        if (tint is Color tc && tintH > 0)  
        {
            g.SetClip(path);
            g.FillR(new RectangleF(0, 0, ctl.Width, tintH), Theme.Mix(tc, t.Surface, mix));
            g.ResetClip();
        }
        g.Stroke(path, t.Border, Card.BorderW);
    }

    const TextFormatFlags NP = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

 
    public static int DualLeft(Graphics g, string main, string sub, Font mf, Font sf, Point p, Color mc, Color sc)
    {
        var huge = new Size(int.MaxValue, int.MaxValue);
        var a = TextRenderer.MeasureText(g, main, mf, huge, NP);
        TextRenderer.DrawText(g, main, mf, p, mc, NP);
        int end = p.X + a.Width;
        if (string.IsNullOrEmpty(sub)) return end;
        string s = "(" + sub + ")";
        var b = TextRenderer.MeasureText(g, s, sf, huge, NP);
        TextRenderer.DrawText(g, s, sf, new Point(end + 5, p.Y + a.Height - b.Height - 2), sc, NP);
        return end + 5 + b.Width;
    }

   
    public static void Dual(Graphics g, string main, string sub, Font mf, Font sf, Rectangle r, Color mc, Color sc)
    {
        var huge = new Size(int.MaxValue, int.MaxValue);
        var a = TextRenderer.MeasureText(g, main, mf, huge, NP);
        string s = string.IsNullOrEmpty(sub) ? "" : "(" + sub + ")";
        var b = s.Length > 0 ? TextRenderer.MeasureText(g, s, sf, huge, NP) : Size.Empty;
        int x = r.X + (r.Width - (a.Width + (s.Length > 0 ? 5 : 0) + b.Width)) / 2, y = r.Y + (r.Height - a.Height) / 2;
        TextRenderer.DrawText(g, main, mf, new Point(x, y), mc, NP);
        if (s.Length > 0) TextRenderer.DrawText(g, s, sf, new Point(x + a.Width + 5, y + a.Height - b.Height - 2), sc, NP);
    }
}

class Card : Panel
{
    public const float BorderW = 3f;  
    public string Title { get; set; } = "";
    public string Sub { get; set; } = "";    
    public Color? Accent { get; set; }      

    public Card()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Padding = new Padding(12, 60, 12, 12);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = Theme.Current; var g = e.Graphics;
        var ac = Accent ?? t.Gold;
        Gfx.Frame(g, this, t, 16, ac, 54, 0.88);
        using var f = Gfx.F(19f, FontStyle.Bold | FontStyle.Italic);
        using var sf = Gfx.F(12f);
        Gfx.DualLeft(g, Title, Sub, f, sf, new Point(21, 8), t.Heading, t.Muted);
        using var line = new Pen(ac, 3f);
        g.DrawLine(line, 22, 48, 78, 48);
    }
}

enum BtnIcon { None, Play, Pause, Stop, Step, RunAll }

class LuxButton : Button
{
    public BtnIcon Icon { get; set; }
    public bool Primary { get; set; }
    public bool OnBackground { get; set; }
    public Color? Swatch { get; set; }
    bool hover, down;
    float hv; 
    readonly System.Windows.Forms.Timer anim = new() { Interval = 16 };

    public LuxButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = Gfx.F(12.5f, FontStyle.Bold);
        DoubleBuffered = true;
        anim.Tick += (_, _) =>
        {
            float target = hover && Enabled ? 1f : 0f;
            hv += (target - hv) * 0.3f;
            if (Math.Abs(target - hv) < 0.02f) { hv = target; anim.Stop(); }
            Invalidate();
        };
    }

    protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }

    protected override void OnMouseEnter(EventArgs e) { hover = true; anim.Start(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; anim.Start(); Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; anim.Start(); Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = Theme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var back = OnBackground ? t.Bg : t.Surface;
        g.Clear(back);
        double k = Enabled ? hv : 0;
        float off = down && Enabled ? 1f : 0f;
        using var path = Gfx.Round(new RectangleF(1.5f, 1.5f + off, Width - 4f, Height - 4f - off), 11);

        Color fill, fg, border;
        if (!Enabled) { fill = back; fg = Theme.Mix(t.Muted, back, 0.35); border = t.Border; }
        else if (Primary)
        {
            fill = down ? ControlPaint.Dark(t.Gold, 0.1f) : Theme.Mix(t.Gold, ControlPaint.Light(t.Gold, 0.25f), k);
            fg = t.GoldText; border = fill;
        }
        else
        {
            fill = Theme.Mix(back, t.Surface2, k);
            fg = Theme.Mix(t.Text, t.Heading, k);
            border = Theme.Mix(t.Border, t.Gold, k);
        }
        g.Fill(path, fill);
        g.Stroke(path, border, 2.5f + 0.5f * (float)k);
        var textRect = new Rectangle(0, (int)off, Width, Height);
        if (Swatch is Color swatch)
        {
            using var sp = Gfx.Round(new RectangleF(16, (Height - 22) / 2f + off, 22, 22), 6);
            g.Fill(sp, swatch);
            g.Stroke(sp, t.Text, 1.5f);
            textRect = new Rectangle(42, (int)off, Width - 46, Height);
        }
        if (Icon == BtnIcon.None) { g.Center(Text, Font, textRect, fg); return; }

       
        const TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        var ts = TextRenderer.MeasureText(g, Text, Font, new Size(int.MaxValue, int.MaxValue), fl);
        int sx = (Width - (14 + 8 + ts.Width)) / 2;
        DrawIcon(g, Icon, new RectangleF(sx, (Height - 14) / 2f + off, 14, 14), fg);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(sx + 22, (int)off, ts.Width + 6, Height), fg,
            fl | TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    static void DrawIcon(Graphics g, BtnIcon ic, RectangleF r, Color c)
    {
        using var b = new SolidBrush(c);
        float x = r.X, y = r.Y, s = r.Width;
        switch (ic)
        {
            case BtnIcon.Play:
                g.FillPolygon(b, new[] { new PointF(x + 2, y), new PointF(x + s, y + s / 2), new PointF(x + 2, y + s) });
                break;
            case BtnIcon.Pause:
                g.FillRectangle(b, x + 1, y, 4, s); g.FillRectangle(b, x + s - 5, y, 4, s);
                break;
            case BtnIcon.Stop:
                g.FillRectangle(b, x + 1, y + 1, s - 2, s - 2);
                break;
            case BtnIcon.Step:
                g.FillPolygon(b, new[] { new PointF(x, y), new PointF(x + s - 4, y + s / 2), new PointF(x, y + s) });
                g.FillRectangle(b, x + s - 3, y, 3, s);
                break;
            case BtnIcon.RunAll:
                g.FillPolygon(b, new[] { new PointF(x, y), new PointF(x + s / 2, y + s / 2), new PointF(x, y + s) });
                g.FillPolygon(b, new[] { new PointF(x + s / 2, y), new PointF(x + s, y + s / 2), new PointF(x + s / 2, y + s) });
                break;
        }
    }
}


class ShimmerLine : Control
{
    public ShimmerLine() { DoubleBuffered = true; Height = 3; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = Theme.Current; var g = e.Graphics;
        g.Clear(t.Bg);
        g.FillR(new RectangleF(0, 0, Width, Height), Color.FromArgb(80, t.Gold));
        float x = (float)(Fx.Shimmer % (Width + 500f)) - 400f;
        var rect = new RectangleF(x, 0, 400, Height);
        using var br = new LinearGradientBrush(rect, Color.Transparent, Color.Transparent, 0f)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = new[] { 0f, 0.5f, 1f },
                Colors = new[] { Color.FromArgb(0, t.Gold), ControlPaint.Light(t.Gold, 0.5f), Color.FromArgb(0, t.Gold) }
            }
        };
        g.FillRectangle(br, rect);
    }
}

class StatCard : Control
{
    public string Caption { get; set; } = "";
    public string Sub { get; set; } = "";
    public Color? Accent { get; set; }
    public string Suffix { get; set; } = "";
    public string Format { get; set; } = "0.00";
    double cur, target; bool has;

    public StatCard() { DoubleBuffered = true; ResizeRedraw = true; }

    public void SetTarget(double v) { target = v; if (!has) { cur = 0; has = true; } Invalidate(); }
    public void ClearValue() { has = false; Invalidate(); }

    public void Step()
    {
        if (!has) return;
        double d = target - cur;
        if (Math.Abs(d) < 0.005) { if (cur != target) { cur = target; Invalidate(); } return; }
        cur += d * 0.2; Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = Theme.Current; var g = e.Graphics;
        var ac = Accent ?? t.Gold;
        Gfx.Frame(g, this, t, 14, ac, Height, 0.93);
        using (var ap = Gfx.Round(new RectangleF(12, 16, 6, Height - 36), 3f)) g.Fill(ap, ac);
        using var cf = Gfx.F(14f);
        using var sf = Gfx.F(11.5f);
        using var vf = Gfx.F(28f, FontStyle.Bold);
        Gfx.DualLeft(g, Caption, Sub, cf, sf, new Point(29, 10), t.Muted, t.Muted);
        TextRenderer.DrawText(g, has ? cur.ToString(Format) + Suffix : "—", vf, new Point(22, 50), Theme.Mix(ac, t.Text, 0.35));
    }
}

class GanttPanel : Control
{
    List<Segment> segs = new();
    int total;
    double progress;

    public GanttPanel() { DoubleBuffered = true; ResizeRedraw = true; }

    public int Total => total;
    public double Progress { get => progress; set { progress = value; Invalidate(); } }

    public void Set(List<Segment> s, int tot) { segs = s; total = tot; Invalidate(); }

    float BarH => Math.Max(24f, Math.Min(60f, Height - 44f));
    readonly ToolTip tt = new();
    string lastTip = "";

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        string txt = "";
        if (total > 0)
        {
            double time = (e.X - 6) / ((Width - 24f) / total);
            if (e.Y >= 8 && e.Y <= 8 + BarH && time >= 0 && time < progress)
            {
                var s = segs.FirstOrDefault(x => time >= x.Start && time < x.End);
                if (s != null)
                    txt = (s.Pid < 0 ? "Idle" : "P" + s.Pid) + $":  t = {s.Start} to {s.End}  ({s.End - s.Start} units)";
            }
        }
        if (txt != lastTip) { lastTip = txt; tt.SetToolTip(this, txt); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = Theme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(t.Surface);

        if (total <= 0)
        {
            using var hf = Gfx.F(16f, FontStyle.Italic);
            g.Center("Add processes to see the timeline", hf, ClientRectangle, t.Muted);
            return;
        }

        float left = 6, w = Width - 24f, scale = w / total;
        float barH = BarH, barTop = 8f;
        using var lf = Gfx.F(15f, FontStyle.Bold);
        using var tf = Gfx.F(12f);

        using (var basePen = new Pen(t.Border, 2.5f))
            g.DrawLine(basePen, left, barTop + barH + 6, left + w, barTop + barH + 6);

        int unit = Math.Max(1, (int)Math.Ceiling(14f / scale));
        using (var tick = new Pen(t.Border, 2f))
            for (int k = 0; k <= total; k += unit)
                g.DrawLine(tick, left + k * scale, barTop + barH + 6, left + k * scale, barTop + barH + 10);

        foreach (var s in segs)
        {
            if (progress <= s.Start) continue;
            float x = left + s.Start * scale;
            float full = (s.End - s.Start) * scale;
            float vis = (float)Math.Min(progress - s.Start, s.End - s.Start) * scale;
            if (vis < 3) continue;

            bool running = progress < s.End;
            float pop = Gfx.EaseOut((progress - s.Start) / 0.4);  
            float dh = barH * 0.22f * (1 - pop);
            var rect = new RectangleF(x + 1, barTop + dh, vis - 2, barH - dh);
            var c = s.Pid < 0 ? t.Idle : Theme.ProcColor(s.Pid);

            if (running && s.Pid >= 0)   
            {
                int ga = (int)Math.Clamp(70 + 50 * Math.Sin(Fx.Phase * 4), 0, 255);
                using var gp = Gfx.Round(RectangleF.Inflate(rect, 3, 3), 10);
                g.Stroke(gp, Color.FromArgb(ga, c), 3f);
            }
            using (var path = Gfx.Round(rect, 8))
            using (var br = new LinearGradientBrush(rect, ControlPaint.Light(c, 0.25f), c, LinearGradientMode.Vertical))
            {
                g.FillPath(br, path);
                if (running && s.Pid >= 0)  
                {
                    g.SetClip(path);
                    float sx = rect.X + (float)((Fx.Shimmer * 0.6) % (rect.Width + 80)) - 40;
                    using var sb = new SolidBrush(Color.FromArgb(46, Color.White));
                    g.FillPolygon(sb, new[]
                    {
                        new PointF(sx, rect.Bottom), new PointF(sx + 18, rect.Top),
                        new PointF(sx + 44, rect.Top), new PointF(sx + 26, rect.Bottom)
                    });
                    g.ResetClip();
                }
            }

            if (progress >= s.End - 1e-9 && full > 34)
            {
                float fk = progress >= total ? 1f : Gfx.EaseOut((progress - s.End) / 0.5);
                g.Center(s.Pid < 0 ? "Idle" : "P" + s.Pid, lf, rect,
                         Theme.Mix(c, s.Pid < 0 ? t.Muted : Color.White, fk));
            }

            if (full >= 16)
                TextRenderer.DrawText(g, s.Start.ToString(), tf, new Point((int)x - 4, (int)(barTop + barH + 10)), t.Muted);
        }

        if (progress >= total)
        {
            var tsz = TextRenderer.MeasureText(g, total.ToString(), tf);
            TextRenderer.DrawText(g, total.ToString(), tf,
                new Point((int)(left + w - tsz.Width / 2f), (int)(barTop + barH + 10)), t.Muted);
        }
        else if (progress > 0)
        {
            float px = left + (float)progress * scale;
            using var pen = new Pen(t.Gold, 2.5f);
            g.DrawLine(pen, px, barTop - 2, px, barTop + barH + 8);
            using var dot = new SolidBrush(t.Gold);
            g.FillEllipse(dot, px - 4.5f, barTop - 7, 9, 9);
        }
    }
}


class CpuView : Control
{
    List<ProcResult> rows = new();
    List<Segment> segs = new();
    int total;
    double t;

    public CpuView() { DoubleBuffered = true; ResizeRedraw = true; }

    public double T { get => t; set { t = value; Invalidate(); } }
    public int RunningPid { get; private set; } = -1;

    public void SetData(List<ProcResult> r, List<Segment> s, int tot) { rows = r; segs = s; total = tot; qx.Clear(); qa.Clear(); Invalidate(); }

 
    const float QX0 = 172;
    readonly Dictionary<int, float> qx = new();
    readonly Dictionary<int, float> qa = new();

    int FindRun()
    {
        if (total <= 0 || t >= total - 1e-9) return -1;
        foreach (var s in segs) if (s.Start <= t && t < s.End) return s.Pid;
        return -1;
    }

    List<ProcResult> ComputeReady(int run) =>
        rows.Where(r => r.Arrival <= t && t < r.Completion && r.Id != run)
            .OrderBy(r => r.Arrival).ThenBy(r => r.Id).ToList();

  
    public void Step()
    {
        if (total <= 0) { qx.Clear(); qa.Clear(); return; }
        var ready = ComputeReady(FindRun());
        var ids = new HashSet<int>(ready.Select(r => r.Id));
        foreach (var key in qx.Keys.Where(key => !ids.Contains(key)).ToList()) { qx.Remove(key); qa.Remove(key); }
        for (int i = 0; i < ready.Count; i++)
        {
            int id = ready[i].Id;
            float target = QX0 + i * 82;
            if (!qx.TryGetValue(id, out var cx)) { cx = target + 64; qa[id] = 0f; }
            cx += (target - cx) * 0.25f;
            if (Math.Abs(target - cx) < 0.3f) cx = target;
            qx[id] = cx;
            qa[id] = Math.Min(1f, (qa.TryGetValue(id, out var a0) ? a0 : 0f) + 0.12f);
        }
        Invalidate();
    }

    double Executed(int pid) => segs.Where(s => s.Pid == pid).Sum(s => Math.Max(0, Math.Min(s.End, t) - s.Start));

    protected override void OnPaint(PaintEventArgs e)
    {
        var th = Theme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(th.Surface);

        if (total <= 0)
        {
            using var hf = Gfx.F(16f, FontStyle.Italic);
            g.Center("CPU idle — no processes", hf, ClientRectangle, th.Muted);
            RunningPid = -1;
            return;
        }

        bool allDone = t >= total - 1e-9;
        int run = -1;
        if (!allDone) foreach (var s in segs) if (s.Start <= t && t < s.End) { run = s.Pid; break; }
        RunningPid = run;

        float ox = 8, oy = Math.Max(0f, (Height - 136) / 2f);  
        var body = new RectangleF(ox + 12, oy + 12, 112, 112);
        var rc = run >= 0 ? Theme.ProcColor(run) : th.Gold;
        for (int i = 0; i < 5; i++)
        {
            float d = 16 + i * 20;
            g.FillR(new RectangleF(body.X + d, oy + 2, 6, 10), th.Border);
            g.FillR(new RectangleF(body.X + d, body.Bottom, 6, 10), th.Border);
            g.FillR(new RectangleF(ox + 2, body.Y + d, 10, 6), th.Border);
            g.FillR(new RectangleF(body.Right, body.Y + d, 10, 6), th.Border);
        }
        if (run >= 0)
            for (int k = 1; k <= 3; k++)
            {
                int a = (int)Math.Clamp((90 - k * 22) + 40 * Math.Sin(Fx.Phase * 3 + k), 0, 255);
                using var gp = Gfx.Round(RectangleF.Inflate(body, k * 4, k * 4), 18 + k * 4);
                g.Stroke(gp, Color.FromArgb(a, rc), 2.5f);
            }
        using (var bp = Gfx.Round(body, 18))
        {
            g.Fill(bp, th.Surface2);
            g.Stroke(bp, run >= 0 ? rc : th.Gold, 3.5f);
        }

        var ring = new RectangleF(body.X + 14, body.Y + 14, 84, 84);
        using (var bg = new Pen(th.Border, 9f)) g.DrawEllipse(bg, ring);
        double frac = 0; int remain = 0;
        if (run >= 0)
        {
            var row = rows.FirstOrDefault(r => r.Id == run);
            if (row != null && row.Burst > 0)
            {
                frac = Math.Min(1, Executed(run) / row.Burst);
                remain = Math.Max(0, (int)Math.Ceiling(row.Burst - Executed(run) - 1e-9));
            }
        }
        else if (allDone) frac = 1;
        if (frac > 0)
        {
            using var arc = new Pen(allDone ? th.Gold : rc, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(arc, ring, -90, (float)(Math.Min(frac, 0.9999) * 360));
        }
        using (var cf = Gfx.F(run >= 0 ? 28f : 14f, FontStyle.Bold))
            g.Center(run >= 0 ? "P" + run : allDone ? "DONE" : "IDLE", cf, ring,
                run >= 0 ? th.Text : allDone ? th.Heading : th.Muted);

        float x0 = 172;
        int vy = Math.Max(0, (Height - 140) / 2);
        using var lbl = Gfx.F(14f, FontStyle.Bold);
        using var big = Gfx.F(22f, FontStyle.Bold);
        using var vsf = Gfx.F(11.5f);
        Gfx.DualLeft(g, "Ready queue", "hàng đợi sẵn sàng", lbl, vsf, new Point((int)x0 + 3, vy), th.Muted, th.Muted);
        TextRenderer.DrawText(g, "t = " + (int)Math.Floor(Math.Min(t, total)), big,
            new Rectangle(0, vy, Width - 6, 34), th.Heading, TextFormatFlags.Right | TextFormatFlags.Top);

       
        string info = run >= 0 ? $"Running P{run}  ·  {remain} left" : allDone ? "All processes finished" : "CPU idle";
        using var inf = Gfx.F(14f, FontStyle.Italic);
        TextRenderer.DrawText(g, info, inf, new Rectangle(0, vy + 36, Width - 6, 26), th.Muted,
            TextFormatFlags.Right | TextFormatFlags.Top);
        float bw = 260, bx = Width - 6 - bw, pf = (float)Math.Min(1, t / total);
        g.FillR(new RectangleF(bx, vy + 70, bw, 8), th.Border);
        g.FillR(new RectangleF(bx, vy + 70, bw * pf, 8), th.Gold);

        var ready = rows.Where(r => r.Arrival <= t && t < r.Completion && r.Id != run)
                        .OrderBy(r => r.Arrival).ThenBy(r => r.Id).ToList();
        int maxBoxes = Math.Max(1, (int)((Width - x0 - 300) / 82));
        using var nf = Gfx.F(16f, FontStyle.Bold);
        using var sf = Gfx.F(12f);
        if (ready.Count == 0)
        {
            using var ef = Gfx.F(14f, FontStyle.Italic);
            TextRenderer.DrawText(g, "empty", ef, new Point((int)x0, vy + 34), th.Muted);
        }
        for (int i = 0; i < Math.Min(ready.Count, maxBoxes); i++)
        {
            var r = ready[i];
            float qxPos = qx.TryGetValue(r.Id, out var cxv) ? cxv : x0 + i * 82;
            float qk = qa.TryGetValue(r.Id, out var cav) ? cav : 1f;
            var c = Theme.Mix(th.Surface, Theme.ProcColor(r.Id), qk);
            double ex = Executed(r.Id);
            int left = Math.Max(0, (int)Math.Ceiling(r.Burst - ex - 1e-9));
            var box = new RectangleF(qxPos, vy + 28, 72, 56);
            if (box.Right > Width - 4) continue;
            using var bpth = Gfx.Round(box, 11);
            g.Fill(bpth, th.Surface2);
            g.Stroke(bpth, c, 3f);
            g.Center("P" + r.Id, nf, new RectangleF(box.X, box.Y + 2, 72, 26), c);
            g.Center("left " + left, sf, new RectangleF(box.X, box.Y + 26, 72, 18), Theme.Mix(th.Surface2, th.Muted, qk));
            g.FillR(new RectangleF(box.X + 10, box.Bottom - 10, 52, 5), th.Border);
            g.FillR(new RectangleF(box.X + 10, box.Bottom - 10, (float)(52 * Math.Min(1, ex / r.Burst)), 5), c);
        }
        if (ready.Count > maxBoxes)
            TextRenderer.DrawText(g, "+" + (ready.Count - maxBoxes), nf, new Point((int)(x0 + maxBoxes * 82), vy + 38), th.Muted);

        Gfx.DualLeft(g, "Finished", "đã hoàn thành", lbl, vsf, new Point((int)x0 + 3, vy + 88), th.Muted, th.Muted);
        var done = rows.Where(r => r.Completion <= t + 1e-9).OrderBy(r => r.Completion).ToList();
        using var df = Gfx.F(13f, FontStyle.Bold);
        for (int i = 0; i < done.Count; i++)
        {
            var chip = new RectangleF(x0 + i * 74, vy + 114, 66, 24);
            if (chip.Right > Width - 4) break;
            float pk = Gfx.EaseOut(t - done[i].Completion);  
            float sc = 0.55f + 0.45f * pk;
            var shown = new RectangleF(chip.X + chip.Width * (1 - sc) / 2, chip.Y + chip.Height * (1 - sc) / 2,
                                       chip.Width * sc, chip.Height * sc);
            using var cp = Gfx.Round(shown, 8);
            g.Fill(cp, Theme.Mix(th.Surface, Theme.ProcColor(done[i].Id), 0.25 + 0.75 * pk));
            if (pk > 0.6f) g.Center("P" + done[i].Id, df, chip, Color.White);
        }
    }
}

class BarChartView : Control
{
    List<ProcResult> rows = new();
    double t;

    public BarChartView() { DoubleBuffered = true; ResizeRedraw = true; }

    public double T { get => t; set { if (value == t) return; t = value; Invalidate(); } }
    public void SetData(List<ProcResult> r) { rows = r; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var th = Theme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(th.Surface);
        if (rows.Count == 0)
        {
            using var hf = Gfx.F(14f, FontStyle.Italic);
            g.Center("Run the simulation to compare processes", hf, ClientRectangle, th.Muted);
            return;
        }
        using var lf = Gfx.F(12f);
        using var vf = Gfx.F(12f, FontStyle.Bold);
        Color cw = th.Gold, ct = Theme.ProcColor(2);

     
        using var lsf = Gfx.F(10.5f);
        g.FillR(new RectangleF(8, 8, 12, 12), cw);
        int lx = Gfx.DualLeft(g, "Waiting", "chờ", lf, lsf, new Point(24, 4), th.Muted, th.Muted);
        g.FillR(new RectangleF(lx + 16, 8, 12, 12), ct);
        Gfx.DualLeft(g, "Turnaround", "quay vòng", lf, lsf, new Point(lx + 32, 4), th.Muted, th.Muted);

        var plot = new RectangleF(36, 42, Math.Max(40, Width - 46), Math.Max(40, Height - 42 - 28));
        double max = Math.Max(1, rows.Max(r => Math.Max(r.Waiting, r.Turnaround)));
        using (var gl = new Pen(th.Border, 1f))
            foreach (float fr in new[] { 0.5f, 1f })
            {
                float gy = plot.Bottom - plot.Height * fr;
                g.DrawLine(gl, plot.Left, gy, plot.Right, gy);
                TextRenderer.DrawText(g, (max * fr).ToString("0.#"), lf, new Rectangle(0, (int)gy - 10, 34, 20), th.Muted,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

        float slot = plot.Width / rows.Count, bw = Math.Min(28f, slot * 0.34f);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            float cx = plot.Left + slot * (i + 0.5f);
            float k = Gfx.EaseOut(t - r.Completion + 1);  
            float hw = (float)(plot.Height * r.Waiting / max) * k, ht = (float)(plot.Height * r.Turnaround / max) * k;
            g.FillR(new RectangleF(cx - bw - 2, plot.Bottom - hw, bw, hw), cw);
            g.FillR(new RectangleF(cx + 2, plot.Bottom - ht, bw, ht), ct);
            if (k >= 0.99f)
            {
                g.Center(r.Waiting.ToString(), vf, new RectangleF(cx - bw - 12, plot.Bottom - hw - 18, bw + 20, 16), th.Text);
                g.Center(r.Turnaround.ToString(), vf, new RectangleF(cx - 8, plot.Bottom - ht - 18, bw + 20, 16), th.Text);
            }
            g.Center("P" + r.Id, vf, new RectangleF(cx - 24, plot.Bottom + 4, 48, 20), Theme.ProcColor(r.Id));
        }
        using var bp = new Pen(th.Border, 2.5f);
        g.DrawLine(bp, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
    }
}

class StatusBarView : Control
{
    string leftText = "", rightText = "";

    public StatusBarView() { DoubleBuffered = true; Height = 28; }

    public void Set(string l, string r)
    {
        if (l == leftText && r == rightText) return;
        leftText = l; rightText = r; Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var th = Theme.Current; var g = e.Graphics;
        g.Clear(th.Bg);
        g.FillR(new RectangleF(0, 0, Width, 2), th.Border);
        using var f = Gfx.F(12f);
        const TextFormatFlags fl = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g, leftText, f, new Rectangle(28, 2, Math.Max(10, Width / 2), Height - 2), th.Muted, fl | TextFormatFlags.Left);
        TextRenderer.DrawText(g, rightText, f, new Rectangle(Width / 2, 2, Math.Max(10, Width / 2 - 28), Height - 2), th.Muted, fl | TextFormatFlags.Right);
    }
}

class DualLabel : Control
{
    public string Main { get; set; } = "";
    public string Sub { get; set; } = "";

    public DualLabel() { DoubleBuffered = true; Size = new Size(200, 28); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = Theme.Current;
        e.Graphics.Clear(t.Surface);
        using var mf = Gfx.F(13f);
        using var sf = Gfx.F(11f);
        Gfx.DualLeft(e.Graphics, Main, Sub, mf, sf, new Point(0, 2), t.Muted, t.Muted);
    }
}

class ScrollPanel : Panel
{
    public ScrollPanel()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        DoubleBuffered = true;
    }
}


class AvgFooter : Control
{
    readonly DataGridView grid;
    double[]? cur, target;

    public AvgFooter(DataGridView g)
    {
        grid = g;
        DoubleBuffered = true; ResizeRedraw = true;
        Height = 56;
        g.ColumnWidthChanged += (_, _) => Invalidate();
        g.SizeChanged += (_, _) => Invalidate();
    }

    public void SetValues(double[]? v)
    {
        target = v;
        if (v == null) cur = null;
        else if (cur == null || cur.Length != v.Length) cur = new double[v.Length];
        Invalidate();
    }

    
    public void Step()
    {
        if (cur == null || target == null) return;
        bool changed = false;
        for (int i = 0; i < cur.Length; i++)
        {
            double d = target[i] - cur[i];
            if (Math.Abs(d) < 0.005) { if (cur[i] != target[i]) { cur[i] = target[i]; changed = true; } }
            else { cur[i] += d * 0.2; changed = true; }
        }
        if (changed) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var th = Theme.Current; var g = e.Graphics;
        g.Clear(th.Surface2);
        g.FillR(new RectangleF(0, 0, Width, 3), th.Gold);
        if (cur == null) return;
        using var mf = Gfx.F(14.5f, FontStyle.Bold);
        using var sf = Gfx.F(11f);
        int x = 0;
        for (int i = 0; i < grid.Columns.Count; i++)
        {
            int w = grid.Columns[i].Width;
            var cell = new Rectangle(x, 3, w, Height - 3);
            x += w;
            if (i == 0)   
            {
                using var af = Gfx.Fit(g, "Average", 14.5f, FontStyle.Bold, w - 8);
                g.Center("Average", af, new Rectangle(cell.X, cell.Y + 5, w, 26), th.Heading);
                g.Center("(trung bình)", sf, new Rectangle(cell.X, cell.Y + 30, w, 20), th.Muted);
            }
            else if (i - 1 < cur.Length)
                g.Center(cur[i - 1].ToString("0.00"), mf, cell, th.Heading);
        }
    }
}


record CmpEntry(string Name, string Full, string Vi, Color Accent, SimResult R);


class CompareView : Control
{
    List<CmpEntry> rows = new();
    double t, reveal = 1;

    const int NameW = 250, HeadH = 56, RowH = 72, Metrics = 5;

    static readonly (string Main, string Sub)[] Heads =
    {
        ("Avg waiting", "chờ TB"), ("Avg turnaround", "quay vòng TB"), ("Avg response", "đáp ứng TB"),
        ("CPU utilization", "hiệu suất CPU"), ("Context switches", "số lần chuyển")
    };

    public CompareView() { DoubleBuffered = true; ResizeRedraw = true; }

    public double T { get => t; set { if (value == t) return; t = value; Invalidate(); } }

    public void SetData(List<CmpEntry> r, bool replay)
    {
        rows = r;
        if (replay) reveal = 0;
        Invalidate();
    }

   
    public void Step()
    {
        if (reveal >= 1) return;
        reveal = Math.Min(1, reveal + 0.03);
        Invalidate();
    }

    static double Metric(SimResult r, int m) => m switch
    {
        0 => r.AvgWaiting, 1 => r.AvgTurnaround, 2 => r.AvgResponse, 3 => r.CpuUtilization, _ => r.ContextSwitches
    };
    static bool HigherBetter(int m) => m == 3;
    static string Fmt(int m, double v) => m == 4 ? Math.Round(v).ToString("0") : m == 3 ? v.ToString("0.0") + "%" : v.ToString("0.00");

    static void Head(Graphics g, string main, string sub, Rectangle r, Theme th)
    {
        string s = "(" + sub + ")";
        using var mf = Gfx.Fit(g, main, 14f, FontStyle.Bold, r.Width - 8);
        using var sf = Gfx.Fit(g, s, 11f, FontStyle.Regular, r.Width - 8);
        g.Center(main, mf, new Rectangle(r.X, r.Y + 5, r.Width, 24), th.Heading);
        g.Center(s, sf, new Rectangle(r.X, r.Y + 30, r.Width, 20), th.Muted);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var th = Theme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(th.Surface);

        if (rows.Count == 0)
        {
            using var hf = Gfx.F(16f, FontStyle.Italic);
            g.Center("Add processes to compare the algorithms", hf, ClientRectangle, th.Muted);
            return;
        }

        int n = rows.Count, W = Width;
        int mw = Math.Clamp((W - NameW - 24 - 260) / Metrics, 96, 170);
        int gx = NameW + mw * Metrics + 12, gw = W - gx - 12;
        bool showGantt = gw >= 140;
        var green = Theme.ProcColor(1);
   
        var vals = new double[n, Metrics];
        var best = new bool[n, Metrics];
        var maxv = new double[Metrics];
        for (int m = 0; m < Metrics; m++)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                vals[i, m] = Metric(rows[i].R, m);
                lo = Math.Min(lo, vals[i, m]); hi = Math.Max(hi, vals[i, m]);
            }
            double bv = HigherBetter(m) ? hi : lo;
            bool allEq = Math.Abs(hi - lo) < 1e-9;
            for (int i = 0; i < n; i++) best[i, m] = !allEq && Math.Abs(vals[i, m] - bv) < 1e-9;
            maxv[m] = m == 3 ? 100 : Math.Max(1e-9, hi);
        }

     
        g.FillR(new RectangleF(0, 0, W, HeadH), Theme.Mix(Theme.ProcColor(8), th.Surface, 0.88));
        Head(g, "Algorithm", "thuật toán", new Rectangle(0, 0, NameW, HeadH), th);
        for (int m = 0; m < Metrics; m++)
            Head(g, Heads[m].Main, Heads[m].Sub, new Rectangle(NameW + m * mw, 0, mw, HeadH), th);
        if (showGantt) Head(g, "Timeline", "dòng thời gian", new Rectangle(gx, 0, gw, HeadH), th);
        g.FillR(new RectangleF(0, HeadH - 3, W, 3), th.Border);

        int maxTotal = Math.Max(1, rows.Max(x => x.R.Makespan));

   
        for (int i = 0; i < n; i++)
        {
            var row = rows[i];
            var rr = new Rectangle(0, HeadH + i * RowH, W, RowH);
            bool current = row.Name == "SJF";   
            if (current) g.FillR(rr, Theme.Mix(row.Accent, th.Surface, 0.93));

            using (var ap = Gfx.Round(new RectangleF(12, rr.Y + 12, 6, RowH - 24), 3f)) g.Fill(ap, row.Accent);

            using var nf = Gfx.F(18f, FontStyle.Bold);
            using var ff = Gfx.F(11f);
            using var vf = Gfx.F(10.5f);
            TextRenderer.DrawText(g, row.Name, nf, new Point(28, rr.Y + 5), Theme.Mix(row.Accent, th.Text, 0.25));
            TextRenderer.DrawText(g, row.Full, ff, new Point(28, rr.Y + 34), th.Muted);
            TextRenderer.DrawText(g, "(" + row.Vi + ")", vf, new Point(28, rr.Y + 51), th.Muted);
            if (current)
            {
                var nsz = TextRenderer.MeasureText(g, row.Name, nf);
                using var bf = Gfx.F(10f, FontStyle.Bold);
                var badge = new RectangleF(28 + nsz.Width + 6, rr.Y + 12, 78, 20);
                using var bp = Gfx.Round(badge, 10);
                g.Fill(bp, row.Accent);
                g.Center("đang dùng", bf, badge, Color.White);
            }

            float k = Gfx.EaseOut((reveal - i * 0.1) / 0.8);   
            for (int m = 0; m < Metrics; m++)
            {
                var cell = new Rectangle(NameW + m * mw, rr.Y, mw, RowH);
                double v = vals[i, m];
                bool isBest = best[i, m];
                if (isBest)
                {
                    using var hp = Gfx.Round(new RectangleF(cell.X + 6, cell.Y + 6, cell.Width - 12, RowH - 14), 10);
                    g.Fill(hp, Theme.Mix(green, th.Surface, 0.88));
                    g.Stroke(hp, Theme.Mix(green, th.Surface, 0.5), 2f);
                }
                using var valf = Gfx.F(17f, FontStyle.Bold);
                g.Center(Fmt(m, v * k), valf, new Rectangle(cell.X, cell.Y + 8, cell.Width, 28),
                         isBest ? Theme.Mix(green, th.Text, 0.35) : th.Text);

                float bw = cell.Width - 32;
                var track = new RectangleF(cell.X + 16, cell.Y + 42, bw, 7);
                using (var tp = Gfx.Round(track, 3.5f)) g.Fill(tp, th.Border);
                float fw = (float)Math.Clamp(v / maxv[m], 0, 1) * bw * k;
                if (fw >= 1)
                    using (var fp = Gfx.Round(new RectangleF(track.X, track.Y, fw, track.Height), 3.5f))
                        g.Fill(fp, isBest ? green : row.Accent);

                if (isBest)
                {
                    using var sf2 = Gfx.F(10.5f, FontStyle.Bold);
                    g.Center("★ best", sf2, new Rectangle(cell.X, cell.Y + 51, cell.Width, 16), Theme.Mix(green, th.Text, 0.3));
                }
            }

            if (showGantt)
            {
                float scale = (float)gw / maxTotal;
                float top = rr.Y + 14, sh = 28;
                using (var tp = Gfx.Round(new RectangleF(gx, top, gw, sh), 6))
                    g.Fill(tp, Theme.Mix(th.Border, th.Surface, 0.55));
                using var lf = Gfx.F(12f, FontStyle.Bold);
                using var tf = Gfx.F(10f);
                foreach (var sg in row.R.Gantt)
                {
                    if (t <= sg.Start) break;
                    float vis = (float)(Math.Min(t, sg.End) - sg.Start) * scale;
                    if (vis < 2) continue;
                    float x = gx + sg.Start * scale;
                    var rect = new RectangleF(x + 0.5f, top, vis - 1, sh);
                    var c = sg.Pid < 0 ? th.Idle : Theme.ProcColor(sg.Pid);
                    using (var sp = Gfx.Round(rect, 5)) g.Fill(sp, c);
                    float full = (sg.End - sg.Start) * scale;
                    if (vis >= full - 0.5f && full >= 26)
                        g.Center(sg.Pid < 0 ? "Idle" : "P" + sg.Pid, lf, rect, sg.Pid < 0 ? th.Muted : Color.White);
                    if (full >= 18)
                        TextRenderer.DrawText(g, sg.Start.ToString(), tf, new Point((int)x - 4, (int)(top + sh + 3)), th.Muted);
                }
                int tot = row.R.Makespan;
                if (t >= tot && tot > 0)
                {
                    string ts = tot.ToString();
                    var tsz = TextRenderer.MeasureText(g, ts, tf);
                    TextRenderer.DrawText(g, ts, tf, new Point((int)(gx + tot * scale - tsz.Width / 2f), (int)(top + sh + 3)), th.Muted);
                }
                else if (t > 0)
                {
                    float px = gx + (float)t * scale;
                    using var pen = new Pen(th.Gold, 2f);
                    g.DrawLine(pen, px, top - 4, px, top + sh + 4);
                }
            }

            g.FillR(new RectangleF(0, rr.Bottom - 2, W, 2), th.Border);
        }

        string Winners(int m)
        {
            var w = Enumerable.Range(0, n).Where(i => best[i, m]).Select(i => rows[i].Name).ToList();
            return w.Count == 0 ? "bằng nhau" : string.Join(", ", w);
        }
        var fc = rows.FirstOrDefault(x => x.Name == "FCFS"); var sj = rows.FirstOrDefault(x => x.Name == "SJF");
        string cmpText = "";
        if (fc != null && sj != null && fc.R.AvgWaiting > 1e-9)
        {
            double pct = (sj.R.AvgWaiting - fc.R.AvgWaiting) / fc.R.AvgWaiting * 100;
            cmpText = $"   ·   SJF so với FCFS, thời gian chờ TB: {(pct > 0 ? "+" : "")}{pct:0.#}%";
        }
        string msg = $"Chờ TB thấp nhất (lowest waiting): {Winners(0)}   ·   Ít chuyển ngữ cảnh nhất (fewest switches): {Winners(4)}{cmpText}";
        int by = HeadH + n * RowH + 8;
        var band = new RectangleF(8, by, W - 16, Math.Min(38, Height - by - 4));
        if (band.Height > 20)
        {
            using var bp = Gfx.Round(band, 10);
            g.Fill(bp, Theme.Mix(th.Gold, th.Surface, 0.9));
            using var mf = Gfx.Fit(g, msg, 13.5f, FontStyle.Italic, (int)band.Width - 24);
            g.Center(msg, mf, band, th.Heading);
        }
    }
}


class TabStrip : Control
{
    public string[] Items { get; set; } = Array.Empty<string>();
    public event EventHandler? SelectedChanged;
    int sel, hot = -1;
    float ux, uw;
    bool init;
    readonly System.Windows.Forms.Timer anim = new() { Interval = 16 };

    public TabStrip()
    {
        DoubleBuffered = true; ResizeRedraw = true;
        Cursor = Cursors.Hand;
        anim.Tick += (_, _) =>
        {
            GetTarget(out float tx, out float tw);
            ux += (tx - ux) * 0.25f; uw += (tw - uw) * 0.25f;
            if (Math.Abs(tx - ux) < 0.5f && Math.Abs(tw - uw) < 0.5f) { ux = tx; uw = tw; anim.Stop(); }
            Invalidate();
        };
    }

    protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }

    public int Selected
    {
        get => sel;
        set
        {
            if (sel == value) return;
            sel = value; anim.Start(); Invalidate();
            SelectedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    float TabW => Items.Length == 0 ? Width : (float)Width / Items.Length;

    void GetTarget(out float x, out float w) { w = TabW - 28; x = sel * TabW + 14; }

    int HitTab(int px) => Items.Length == 0 ? -1 : Math.Clamp((int)(px / TabW), 0, Items.Length - 1);

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = HitTab(e.X); if (h != hot) { hot = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); int h = HitTab(e.X); if (h >= 0) Selected = h; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var th = Theme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(th.Surface);
        if (Items.Length == 0) return;
        if (!init) { GetTarget(out ux, out uw); init = true; }

        g.FillR(new RectangleF(0, Height - 3, Width, 3), th.Border);
        using var f = Gfx.F(15.5f, FontStyle.Bold);
        for (int i = 0; i < Items.Length; i++)
        {
            var r = new RectangleF(i * TabW, 0, TabW, Height - 6);
            var c = i == sel ? th.Heading : i == hot ? th.Text : th.Muted;
            g.Center(Items[i], f, r, c);
        }
        using var up = Gfx.Round(new RectangleF(ux, Height - 5, Math.Max(8, uw), 5), 2.5f);
        g.Fill(up, th.Gold);
    }
}

class MemberCard : Control
{
    public string PersonName { get; set; } = "";
    public string Role { get; set; } = "";
    public Color Accent { get; set; } = Color.Gray;
    public Image? Photo { get; set; }
    float hv;
    bool hover;
    readonly System.Windows.Forms.Timer anim = new() { Interval = 16 };

    public MemberCard()
    {
        DoubleBuffered = true; ResizeRedraw = true;
        Cursor = Cursors.Hand;   
        anim.Tick += (_, _) =>
        {
            float target = hover ? 1f : 0f;
            hv += (target - hv) * 0.3f;
            if (Math.Abs(target - hv) < 0.02f) { hv = target; anim.Stop(); }
            Invalidate();
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { anim.Dispose(); Photo?.Dispose(); }
        base.Dispose(disposing);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; anim.Start(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; anim.Start(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var th = Theme.Current; var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(th.Surface);

        using (var cp = Gfx.Round(new RectangleF(1.5f, 1.5f, Width - 4f, Height - 4f), 14))
        {
            g.Fill(cp, Theme.Mix(Accent, th.Surface, 0.94 - 0.05 * hv));
            g.Stroke(cp, Theme.Mix(th.Border, Accent, hv), 2.5f);
        }

        float d = Height - 28f;
        var pic = new RectangleF(16, 14, d, d);
        using (var pp = new GraphicsPath())
        {
            pp.AddEllipse(pic);
            if (Photo != null)
            {
                g.SetClip(pp);
                float k = Math.Max(d / Photo.Width, d / Photo.Height);   
                g.DrawImage(Photo, pic.X + (d - w) / 2, pic.Y + (d - h) / 2, w, h);
                g.ResetClip();
            }
            else
            {
                g.Fill(pp, Accent);
                string word = PersonName.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "?";
                using var inf = Gfx.F(28f, FontStyle.Bold);
                g.Center(word.Substring(0, 1).ToUpper(), inf, pic, Color.White);
            }
        }
        using (var ring = new Pen(Accent, 3f)) g.DrawEllipse(ring, pic);

        using (var af = Gfx.F(26f, FontStyle.Bold))
            TextRenderer.DrawText(g, "›", af, new Rectangle(Width - 38, 0, 30, Height - 4),
                Theme.Mix(Accent, th.Surface, 0.35 + 0.65 * hv),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        int tx = (int)pic.Right + 16, tw = Width - tx - 40;
        const TextFormatFlags fl = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        using var nf = Gfx.Fit(g, PersonName, 15.5f, FontStyle.Bold, tw);
        using var rf = Gfx.Fit(g, Role, 12.5f, FontStyle.Italic, tw);
        TextRenderer.DrawText(g, PersonName, nf, new Rectangle(tx, Height / 2 - 30, tw, 30), th.Text, fl);
        TextRenderer.DrawText(g, Role, rf, new Rectangle(tx, Height / 2 + 2, tw, 24), Theme.Mix(Accent, th.Text, 0.3), fl);
    }
}


class PhotoCircle : Control
{
    public string PersonName { get; set; } = "";
    public Color Accent { get; set; } = Color.Gray;
    public Image? Photo { get; set; }

    public PhotoCircle() { DoubleBuffered = true; ResizeRedraw = true; }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Photo?.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Theme.Current.Surface);
        float d = Math.Min(Width, Height) - 8f;
        var pic = new RectangleF((Width - d) / 2, (Height - d) / 2, d, d);
        using var pp = new GraphicsPath();
        pp.AddEllipse(pic);
        if (Photo != null)
        {
            g.SetClip(pp);
            float k = Math.Max(d / Photo.Width, d / Photo.Height);
            float w = Photo.Width * k, h = Photo.Height * k;
            g.DrawImage(Photo, pic.X + (d - w) / 2, pic.Y + (d - h) / 2, w, h);
            g.ResetClip();
        }
        else
        {
            g.Fill(pp, Accent);
            string word = PersonName.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "?";
            using var inf = Gfx.F(54f, FontStyle.Bold);
            g.Center(word.Substring(0, 1).ToUpper(), inf, pic, Color.White);
        }
        using var ring = new Pen(Accent, 5f);
        g.DrawEllipse(ring, pic);
    }
}
