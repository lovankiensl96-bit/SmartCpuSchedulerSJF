namespace SmartCpuScheduler;

public sealed class Theme
{
    public Color Bg, Surface, Surface2, Text, Muted, Heading, Gold, GoldText, Border, Idle;
    Color t0, m0, h0;   

    static Color C(string hex) => ColorTranslator.FromHtml(hex);
    public static Color Mix(Color a, Color b, double k) => Color.FromArgb(
        (int)(a.R * (1 - k) + b.R * k), (int)(a.G * (1 - k) + b.G * k), (int)(a.B * (1 - k) + b.B * k));

    void Freeze() { t0 = Text; m0 = Muted; h0 = Heading; }

    public static readonly Theme Dark = new()
    {
        Bg = C("#0B0B0F"), Surface = C("#14141B"), Surface2 = C("#1E1E28"),
        Text = C("#F2EBDD"), Muted = C("#A29E92"), Heading = C("#D4AF6A"), Gold = C("#D4AF6A"),
        GoldText = C("#0B0B0F"), Border = C("#2E2B24"), Idle = C("#34343F")
    };

  
    public static readonly Theme Light = new()
    {
        Bg = C("#F7F2E8"), Surface = C("#FFFFFF"), Surface2 = C("#F5F0E4"),
        Text = C("#1A1A1F"), Muted = C("#6A6458"), Heading = C("#8A6A1F"), Gold = C("#8A6A1F"),
        GoldText = C("#FFFFFF"), Border = C("#CDBF9B"), Idle = C("#D9D2C2")
    };

    public static Theme Current = Light;

    static Theme() { Dark.Freeze(); Light.Freeze(); }

  
    public static void SetTextColor(Color? c)
    {
        foreach (var th in new[] { Dark, Light })
        {
            if (c is null) { th.Text = th.t0; th.Muted = th.m0; th.Heading = th.h0; }
            else { th.Text = c.Value; th.Heading = c.Value; th.Muted = Mix(c.Value, th.Surface, 0.35); }
        }
    }

    static readonly Color[] Palette =
    {
        C("#2F7D6B"), C("#3B5B9A"), C("#A03A4A"), C("#6E4A8E"),
        C("#B8862F"), C("#2A7F8F"), C("#B5667A"), C("#7A8B3C")
    };

    public static Color ProcColor(int id) => Palette[((id - 1) % 8 + 8) % 8];
}
