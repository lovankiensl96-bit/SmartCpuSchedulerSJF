using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace SmartCpuScheduler;

public class MainForm : Form
{
    // ── controls ──
    readonly ComboBox cbAlgo = new(), cbSpeed = new();
    readonly DataGridView gridProc = new(), gridRes = new();
    readonly GanttPanel gantt = new();
    readonly CpuView cpu = new();
    readonly BarChartView bars = new();
    readonly StatusBarView status = new();
    AvgFooter avgFooter = null!;        // dòng Average cố định dưới bảng Results
    readonly StatCard sWt = new() { Caption = "Thời gian chờ TB", Sub = "", Accent = Theme.ProcColor(1) };
    readonly StatCard sTat = new() { Caption = "Thời gian quay vòng TB", Sub = "", Accent = Theme.ProcColor(2) };
    readonly StatCard sRt = new() { Caption = "Thời gian đáp ứng TB", Sub = "", Accent = Theme.ProcColor(4) };
    readonly StatCard sUtil = new() { Caption = "Hiệu suất CPU", Sub = "", Suffix = "%", Format = "0.0", Accent = Theme.ProcColor(3) };
    StatCard[] statCards = Array.Empty<StatCard>();

    // thanh tiêu đề
    readonly LuxButton btnTheme = new() { Size = new Size(190, 46), OnBackground = true };
    readonly LuxButton btnImport = new() { Text = "Nhập file", Size = new Size(130, 46), OnBackground = true };
    readonly LuxButton btnExport = new() { Text = "Xuất CSV", Size = new Size(170, 46), OnBackground = true };
    readonly LuxButton btnTextColor = new() { Text = "Màu chữ", Size = new Size(190, 46), OnBackground = true };
    readonly LuxButton btnTextReset = new() { Text = "Mặc định", Size = new Size(120, 46), OnBackground = true };
    readonly LuxButton btnAbout = new() { Text = "Giới thiệu", Size = new Size(120, 46), OnBackground = true };
    ScrollPanel body = null!;

    // điều khiển phát (nằm chung thẻ Gantt chart)
    readonly LuxButton btnPlay = new() { Text = "Chạy", Primary = true, Icon = BtnIcon.Play };
    readonly LuxButton btnPause = new() { Text = "Tạm dừng", Icon = BtnIcon.Pause };
    readonly LuxButton btnStop = new() { Text = "Dừng", Icon = BtnIcon.Stop };
    readonly LuxButton btnStep = new() { Text = "Từng bước", Icon = BtnIcon.Step };
    readonly LuxButton btnRunAll = new() { Text = "Chạy hết", Icon = BtnIcon.RunAll };

    // dữ liệu tiến trình
    readonly LuxButton btnSample = new() { Text = "Dữ liệu mẫu" };
    readonly LuxButton btnRandom = new() { Text = "Ngẫu nhiên" };
    readonly LuxButton btnClear = new() { Text = "Xóa hết" };
    readonly LuxButton btnAdd = new() { Text = "Thêm tiến trình" };
    readonly LuxButton btnRemove = new() { Text = "Xóa dòng chọn" };
    readonly ToolTip tip = new();

    // ── bố cục ──
    const int GapPx = 14;            // khoảng cách giữa các khối
    const int LeftColWidth = 460;    // cột trái: Control panel + Processes
    const int CardHeight = 216;      // Control panel và Live CPU cao bằng nhau để thẳng hàng
    const int MinContentHeight = 980;   // chiều cao khối chính tối thiểu (đủ chỗ cho bảng Results 6 dòng + Average)
    const int MaxImportRows = 50;       // số tiến trình tối đa khi Import
    const int MaxImportValue = 1000;    // Arrival / Burst tối đa khi Import

    // ── state ──
    readonly System.Windows.Forms.Timer ui = new() { Interval = 25 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    static readonly double[] Speeds = { 0.5, 1, 2, 4 };
    const double MsPerUnit = 600.0;
    bool hasResult, playing, dark;   // dark = false: mặc định nền trắng
    double T;          // thời điểm đích (do Play / Step / Run all đặt)
    double shownT;     // thời điểm đang hiển thị: chạy mượt tới T để Step / Run all / Stop có hoạt hình
    int lastRun = -2;
    SimResult? last;

    public MainForm()
    {
        Text = "Smart CPU Scheduler — SJF";
        ClientSize = new Size(1440, 900);
        MinimumSize = new Size(1280, 700);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        Font = new Font("Times New Roman", 13f);
        DoubleBuffered = true;

        BuildUi();
        WireEvents();
        LoadSample();
        ApplyTheme();

        ui.Start();
        Shown += (_, _) => Play();   // tự chạy demo khi mở app
    }

    // ───────────────────────── UI ─────────────────────────
    static Label MakeLabel(string text, Font f, string tag, Point loc) =>
        new() { Text = text, Font = f, Tag = tag, AutoSize = true, BackColor = Color.Transparent, Location = loc };

    /// <summary>Bảng nhiều cột bằng nhau, trong suốt, đặt vừa trong một thẻ.</summary>
    static TableLayoutPanel MakeRow(int columns, DockStyle dock, int height = 0)
    {
        var t = new TableLayoutPanel
        {
            Dock = dock, ColumnCount = columns, RowCount = 1,
            Margin = new Padding(0), Padding = new Padding(0), Tag = "transparent"
        };
        if (height > 0) t.Height = height;
        for (int i = 0; i < columns; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return t;
    }

    /// <summary>Đặt nút vào ô của bảng, lấp đầy ô và chừa khe giữa các nút.</summary>
    static void Cell(TableLayoutPanel row, LuxButton b, int col, bool lastCol, int top = 0)
    {
        b.Dock = DockStyle.Fill;
        b.Margin = new Padding(0, top, lastCol ? 0 : 10, 0);
        row.Controls.Add(b, col, 0);
    }

    void BuildUi()
    {
        // ── Header ──
        var header = new Panel { Dock = DockStyle.Top, Height = 108 };
        header.Controls.Add(MakeLabel("♦", new Font("Times New Roman", 26f), "gold", new Point(24, 30)));
        header.Controls.Add(MakeLabel("Smart CPU Scheduler", new Font("Times New Roman", 34f, FontStyle.Bold), "text", new Point(62, 6)));
        header.Controls.Add(MakeLabel("Ưu tiên công việc ngắn nhất  ·  SJF",
            new Font("Times New Roman", 15f, FontStyle.Italic), "muted", new Point(66, 68)));
        header.Controls.Add(btnTheme);
        header.Controls.Add(btnImport);
        header.Controls.Add(btnExport);
        header.Controls.Add(btnTextColor);
        header.Controls.Add(btnTextReset);
        header.Controls.Add(btnAbout);
        void Place()
        {
            btnTheme.Location = new Point(header.Width - btnTheme.Width - 28, 31);
            btnExport.Location = new Point(btnTheme.Left - btnExport.Width - 14, 31);
            btnImport.Location = new Point(btnExport.Left - btnImport.Width - 10, 31);   // ngay cạnh nút Export CSV
            btnTextColor.Location = new Point(btnImport.Left - btnTextColor.Width - 14, 31);
            btnTextReset.Location = new Point(btnTextColor.Left - btnTextReset.Width - 8, 31);
            btnAbout.Location = new Point(btnTextReset.Left - btnAbout.Width - 14, 31);
        }
        header.Resize += (_, _) => Place();
        Place();

        // ── Cột trái ──
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, GapPx, 0), Margin = new Padding(0) };

        // Control panel: Algorithm + Speed, rồi Sample / Random / Clear all
        var cfg = new Card { Title = "Bảng điều khiển", Sub = "", Accent = Theme.ProcColor(5), Dock = DockStyle.Top, Height = CardHeight };
        var ctl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3,
            Margin = new Padding(0), Padding = new Padding(6, 0, 6, 0), Tag = "transparent"
        };
        for (int i = 0; i < 3; i++) ctl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
        ctl.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        ctl.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        ctl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var lblAlgo = new DualLabel
        { Main = "Thuật toán", Sub = "", Size = new Size(260, 28), Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Margin = new Padding(0, 0, 0, 2) };
        var lblSpeed = new DualLabel
        { Main = "Tốc độ", Sub = "", Size = new Size(130, 28), Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Margin = new Padding(0, 0, 0, 2) };

        cbAlgo.DropDownStyle = ComboBoxStyle.DropDownList;
        cbAlgo.FlatStyle = FlatStyle.Flat;
        cbAlgo.Font = new Font("Times New Roman", 14.5f);
        cbAlgo.Items.Add("Ưu tiên công việc ngắn nhất (SJF)");
        cbAlgo.SelectedIndex = 0;
        cbAlgo.Anchor = AnchorStyles.Left | AnchorStyles.Right; cbAlgo.Margin = new Padding(0, 0, 14, 0);

        cbSpeed.DropDownStyle = ComboBoxStyle.DropDownList;
        cbSpeed.FlatStyle = FlatStyle.Flat;
        cbSpeed.Font = new Font("Times New Roman", 14.5f);
        cbSpeed.Items.AddRange(new object[] { "0.5×", "1×", "2×", "4×" });
        cbSpeed.SelectedIndex = 1;
        cbSpeed.Anchor = AnchorStyles.Left | AnchorStyles.Right; cbSpeed.Margin = new Padding(0);

        ctl.Controls.Add(lblAlgo, 0, 0); ctl.SetColumnSpan(lblAlgo, 2);
        ctl.Controls.Add(lblSpeed, 2, 0);
        ctl.Controls.Add(cbAlgo, 0, 1); ctl.SetColumnSpan(cbAlgo, 2);
        ctl.Controls.Add(cbSpeed, 2, 1);

        var dataBtns = MakeRow(3, DockStyle.Fill);
        Cell(dataBtns, btnSample, 0, false, 10);
        Cell(dataBtns, btnRandom, 1, false, 10);
        Cell(dataBtns, btnClear, 2, true, 10);
        ctl.Controls.Add(dataBtns, 0, 2); ctl.SetColumnSpan(dataBtns, 3);
        cfg.Controls.Add(ctl);

        // Processes
        var procCard = new Card { Title = "Tiến trình", Sub = "", Accent = Theme.ProcColor(1), Dock = DockStyle.Fill };
        SetupProcGrid();
        var btnRow = MakeRow(2, DockStyle.Bottom, 56);
        Cell(btnRow, btnAdd, 0, false, 8);
        Cell(btnRow, btnRemove, 1, true, 8);
        procCard.Controls.Add(gridProc);
        procCard.Controls.Add(btnRow);

        var spacer = new Panel { Dock = DockStyle.Top, Height = GapPx };
        left.Controls.Add(procCard);
        left.Controls.Add(spacer);
        left.Controls.Add(cfg);

        // ── Cột phải ──
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = new Padding(0) };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, CardHeight + GapPx));   // Live CPU
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 206 + GapPx));          // Gantt chart + điều khiển phát
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 112 + GapPx));          // 4 thẻ chỉ số
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));                   // Results

        var liveCard = new Card { Title = "CPU trực tiếp", Sub = "", Accent = Theme.ProcColor(2), Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, GapPx) };
        cpu.Dock = DockStyle.Fill;
        liveCard.Controls.Add(cpu);

        // Gantt chart: biểu đồ ở trên, hàng nút Play / Pause / Stop / Step / Run all ở dưới
        var ganttCard = new Card { Title = "Biểu đồ Gantt", Sub = "", Accent = Theme.ProcColor(4), Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, GapPx) };
        gantt.Dock = DockStyle.Fill;
        var playBar = MakeRow(5, DockStyle.Bottom, 52);
        Cell(playBar, btnPlay, 0, false, 8);
        Cell(playBar, btnPause, 1, false, 8);
        Cell(playBar, btnStop, 2, false, 8);
        Cell(playBar, btnStep, 3, false, 8);
        Cell(playBar, btnRunAll, 4, true, 8);
        ganttCard.Controls.Add(gantt);
        ganttCard.Controls.Add(playBar);

        var stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 0, 0, GapPx) };
        for (int i = 0; i < 4; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        statCards = new[] { sWt, sTat, sRt, sUtil };
        for (int i = 0; i < 4; i++)
        {
            statCards[i].Dock = DockStyle.Fill;
            statCards[i].Margin = new Padding(0, 0, i == 3 ? 0 : GapPx, 0);
            stats.Controls.Add(statCards[i], i, 0);
        }

        var resCard = new Card { Title = "Kết quả", Sub = "", Accent = Theme.ProcColor(3), Dock = DockStyle.Fill, Margin = new Padding(0, 0, GapPx, 0) };
        SetupResultGrid(gridRes, "PID", "Đến", "Xử lý", "Kết thúc", "Quay vòng", "Chờ", "Đáp ứng");
        gridRes.Columns[0].FillWeight = 140; gridRes.Columns[0].MinimumWidth = 90;   // cột PID rộng hơn
        for (int i = 1; i < gridRes.Columns.Count; i++) gridRes.Columns[i].MinimumWidth = 64;
        gridRes.CellPainting += ResCellPainting;
        avgFooter = new AvgFooter(gridRes) { Dock = DockStyle.Bottom };
        resCard.Controls.Add(gridRes);
        resCard.Controls.Add(avgFooter);

        var chartCard = new Card { Title = "Thời gian chờ và quay vòng", Sub = "", Accent = Theme.ProcColor(6), Dock = DockStyle.Fill, Margin = new Padding(0) };
        bars.Dock = DockStyle.Fill;
        chartCard.Controls.Add(bars);

        var bottomRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        bottomRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bottomRow.Controls.Add(resCard, 0, 0);
        bottomRow.Controls.Add(chartCard, 1, 0);
        // cửa sổ hẹp: ẩn biểu đồ để bảng Results vẫn đọc được
        void FitBottom()
        {
            bool show = bottomRow.Width >= 1100;
            chartCard.Visible = show;
            bottomRow.ColumnStyles[1].SizeType = show ? SizeType.Percent : SizeType.Absolute;
            bottomRow.ColumnStyles[1].Width = show ? 38 : 0;
            resCard.Margin = new Padding(0, 0, show ? GapPx : 0, 0);
        }
        bottomRow.SizeChanged += (_, _) => FitBottom();

        right.Controls.Add(liveCard, 0, 0);
        right.Controls.Add(ganttCard, 0, 1);
        right.Controls.Add(stats, 0, 2);
        right.Controls.Add(bottomRow, 0, 3);

        // ── Khung chính: hai cột, tự co giãn theo cửa sổ (nhỏ hơn mức tối thiểu thì có thanh cuộn) ──
        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Top, ColumnCount = 2, RowCount = 1, Height = MinContentHeight, Margin = new Padding(0)
        };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LeftColWidth));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.Controls.Add(left, 0, 0);
        main.Controls.Add(right, 1, 0);

        body = new ScrollPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24, 14, 24, 10) };
        body.Controls.Add(main);
        void FitMain() => main.Height = Math.Max(MinContentHeight, body.ClientSize.Height - body.Padding.Vertical - 2);
        body.Resize += (_, _) => FitMain();

        status.Dock = DockStyle.Bottom;
        Controls.Add(body);
        Controls.Add(status);
        Controls.Add(header);
        HookFocus(body);
        FitMain();

        tip.SetToolTip(btnTextColor, "Chọn màu cho toàn bộ chữ");
        tip.SetToolTip(btnTextReset, "Trả màu chữ về mặc định");
        tip.SetToolTip(btnAbout, "Thông tin về ứng dụng");
        tip.SetToolTip(btnPlay, "Chạy mô phỏng từ đầu (hoặc chạy tiếp)");
        tip.SetToolTip(btnPause, "Tạm dừng hoạt ảnh");
        tip.SetToolTip(btnStop, "Dừng và quay về thời điểm 0");
        tip.SetToolTip(btnStep, "Tiến thêm một đơn vị thời gian");
        tip.SetToolTip(btnRunAll, "Nhảy thẳng đến kết quả cuối cùng");
        tip.SetToolTip(btnClear, "Xóa toàn bộ tiến trình");
        tip.SetToolTip(btnSample, "Nạp bộ tiến trình mẫu");
        tip.SetToolTip(btnRandom, "Tạo tiến trình ngẫu nhiên");
        tip.SetToolTip(btnExport, "Lưu kết quả ra file CSV");
        tip.SetToolTip(btnImport, "Nhập tiến trình từ file CSV / TXT (PID, Đến, Burst)");
        tip.SetToolTip(btnTheme, "Chuyển giữa giao diện sáng và tối");
    }

    void SetupProcGrid()
    {
        var g = gridProc;
        g.Dock = DockStyle.Fill;
        g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false;
        g.RowHeadersVisible = false; g.BorderStyle = BorderStyle.None;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.CellPainting += GridCellPainting;
        g.Columns.Add(new DataGridViewTextBoxColumn { Name = "id", HeaderText = "PID", ReadOnly = true, FillWeight = 70 });
        g.Columns.Add(new DataGridViewTextBoxColumn { Name = "arr", HeaderText = "Đến" });
        g.Columns.Add(new DataGridViewTextBoxColumn { Name = "bur", HeaderText = "Xử lý" });
        g.Columns["id"]!.DefaultCellStyle.Format = "\\P0";
    }

    static void SetupResultGrid(DataGridView g, params string[] headers)
    {
        g.Dock = DockStyle.Fill;
        g.ReadOnly = true;
        g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false;
        g.RowHeadersVisible = false; g.BorderStyle = BorderStyle.None;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        foreach (var h in headers)
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, SortMode = DataGridViewColumnSortMode.NotSortable });
    }

    // ───────────────────────── About ─────────────────────────
    const string AppVersion = "2.0";

    /// <summary>Ảnh thành viên: đặt file members/&lt;mã&gt;.png (hoặc .jpg) cạnh file .exe; không có file thì thẻ hiện chữ cái đầu.</summary>
    static Image? LoadMemberPhoto(string key)
    {
        var dir = Path.Combine(Application.StartupPath, "members");
        foreach (var ext in new[] { ".png", ".jpg", ".jpeg" })
        {
            var f = Path.Combine(dir, key + ext);
            if (!File.Exists(f)) continue;
            try
            {
                using var raw = Image.FromFile(f);
                return new Bitmap(raw);   // sao chép để không khoá file
            }
            catch { /* file ảnh hỏng: bỏ qua, dùng chữ cái đầu */ }
        }
        return null;
    }

    void ShowAbout()
    {
        var t = Theme.Current;
        const int W = 780, pad = 32, cw = W - pad * 2, contentH = 350;
        using var dlg = new Form
        {
            Text = "Giới thiệu",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            ClientSize = new Size(W, 640),
            BackColor = t.Surface,
            Font = Font
        };

        var title = new Label
        {
            Text = "Giải thuật lập lịch CPU SJF", AutoSize = true, Location = new Point(pad, 22),
            Font = new Font("Times New Roman", 24f, FontStyle.Bold | FontStyle.Italic),
            ForeColor = t.Heading, BackColor = Color.Transparent
        };

        var extra = new List<Control>();
        int top = 84;   // phần dưới tiêu đề bắt đầu từ đây

        // Logo nhóm (tuỳ chọn): đặt file logo.png cạnh file .exe; không có file thì hộp About vẫn như cũ
        var logoFile = Path.Combine(Application.StartupPath, "logo.png");
        if (File.Exists(logoFile))
        {
            using var raw = Image.FromFile(logoFile);
            var logo = new PictureBox
            {
                Image = new Bitmap(raw),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Size = new Size(96, 96),
                Location = new Point(pad, 18)
            };
            title.Location = new Point(logo.Right + 16, logo.Top + (logo.Height - title.PreferredHeight) / 2);
            extra.Add(logo);
            extra.Add(new Panel { BackColor = t.Border, Location = new Point(pad, 118), Size = new Size(cw, 2) });
            top = 134;
        }

        var tabs = new TabStrip
        {
            Items = new[] { "Giới thiệu", "Thuật toán", "Nhóm thực hiện" },
            Location = new Point(pad, top), Size = new Size(cw, 44)
        };
        int contentTop = top + 52;

        // danh sách người thực hiện (Work = nội dung thực hiện, tạm là nội dung mẫu — sửa lại sau)
        var people = new (string Name, string Role, string Key, int Pal, string Work)[]
{
    ("Nguyễn Đắc Tuấn", "", "tuan", 5,
        "Chọn đề tài, lập kế hoạch; viết lõi thuật toán SJF (web và C#); thiết kế giao diện; kiểm thử tự động; triển khai GitHub Pages; soạn báo cáo, slide và thuyết trình."),

    ("Tòng Nghi Vũ", "", "vu", 1,
        "Tìm và đọc tài liệu về SRTF, SJF, FCFS, tóm tắt cơ sở lý thuyết; chụp ảnh giao diện web và bản C# cho báo cáo"),

    ("Nguyễn Phan Đức", "", "vinh-nguyen", 2,
        "Thiết kế giao diện Windows Forms, bảng nhập liệu và kiểm soát dữ liệu đầu vào. khảo sát."),

    ("Cầm Đức Vinh", "", "vinh-cam", 4,
        "Chạy thử, kiểm thử thủ công bản web và bản C# với nhiều bộ dữ liệu; kiểm tra danh mục tài liệu tham khảo."),

    ("Lường Văn Lập", "", "lap", 6,
        "Thiết kế giao diện Windows Forms, bảng nhập liệu và kiểm soát dữ liệu đầu vào."),

    ("Th.S Phan Trung Kiên", "Giảng viên hướng dẫn", "kien", 3,
        "•  Định hướng đề tài và hướng dẫn nhóm\n" +
        "•  Góp ý, nhận xét sản phẩm"),
};
        int kienIdx = people.Length - 1;
        Action<int>? openMember = null;   // gán ở dưới, sau khi tạo xong các trang

        MemberCard MakeCard(int idx, Size size, Point loc)
        {
            var m = people[idx];
            var card = new MemberCard
            {
                PersonName = m.Name, Role = m.Role, Accent = Theme.ProcColor(m.Pal),
                Photo = LoadMemberPhoto(m.Key), Location = loc, Size = size
            };
            card.Click += (_, _) => openMember?.Invoke(idx);
            return card;
        }

        // một trang nội dung: các mục gồm tiêu đề nhỏ + đoạn văn; tự xuống dòng, phòng hờ có thanh cuộn
        Panel MakePage(params (string Head, string Body)[] sections)
        {
            var p = new Panel
            {
                Location = new Point(pad, contentTop), Size = new Size(cw, contentH),
                BackColor = t.Surface, AutoScroll = true, Visible = false
            };
            int textW = cw - SystemInformation.VerticalScrollBarWidth - 4;
            int y = 4;
            foreach (var sec in sections)
            {
                var h = new Label
                {
                    Text = sec.Head, AutoSize = true, Location = new Point(0, y),
                    Font = new Font("Times New Roman", 15f, FontStyle.Bold | FontStyle.Italic),
                    ForeColor = t.Heading, BackColor = Color.Transparent
                };
                p.Controls.Add(h);
                y += h.PreferredHeight + 2;
                if (sec.Body == "@kien")   // mục đặc biệt: thẻ giảng viên hướng dẫn (bấm để xem chi tiết)
                {
                    p.Controls.Add(MakeCard(kienIdx, new Size(textW, 92), new Point(0, y + 4)));
                    y += 92 + 16;
                    continue;
                }
                var body = new Label
                {
                    Text = sec.Body, AutoSize = true, MaximumSize = new Size(textW, 0), Location = new Point(0, y),
                    Font = new Font("Times New Roman", 13.5f),
                    ForeColor = t.Text, BackColor = Color.Transparent
                };
                p.Controls.Add(body);
                y += body.GetPreferredSize(new Size(textW, 0)).Height + 12;
            }
            return p;
        }

        // trang "Nhóm thực hiện": lưới thẻ 2 cột, không cần cuộn
        Panel MakeTeamPage()
        {
            var p = new Panel
            {
                Location = new Point(pad, contentTop), Size = new Size(cw, contentH),
                BackColor = t.Surface, Visible = false
            };
            int colW = (cw - 14) / 2, cardH = 92;
            for (int i = 0; i < people.Length - 1; i++)   // giảng viên nằm ở trang Giới thiệu
                p.Controls.Add(MakeCard(i, new Size(colW, cardH),
                    new Point(i % 2 * (colW + 14), 6 + i / 2 * (cardH + 14))));
            return p;
        }

        var pages = new[]
        {
            MakePage(
                ("Giới thiệu",
                 "Smart CPU Scheduler là ứng dụng mô phỏng trực quan thuật toán lập lịch CPU. Người dùng nhập các tiến trình " +
                 "(thời điểm đến, thời gian xử lý), ứng dụng tính toán và minh hoạ từng bước quá trình CPU phục vụ chúng."),
                ("Giảng viên hướng dẫn", "@kien"),
                ("Mục tiêu",
                 "Giúp người học hiểu cách bộ lập lịch SJF chọn tiến trình, đọc được biểu đồ Gantt và các chỉ số " +
                 "thời gian chờ, quay vòng, đáp ứng."),
                ("Chức năng chính",
                 "•  Biểu đồ Gantt chạy động; CPU trực tiếp hiển thị CPU, hàng đợi sẵn sàng, tiến trình đã xong\n" +
                 "•  Bảng kết quả, các chỉ số trung bình và biểu đồ thời gian chờ / quay vòng\n" +
                 "•  Nhập tiến trình từ file CSV / TXT (nút Nhập file), xuất kết quả ra CSV\n" +
                 "•  Phím tắt, giao diện sáng / tối")),
            MakePage(
                ("SJF – Ưu tiên công việc ngắn nhất",
                 "Khi CPU rảnh, bộ lập lịch chọn trong số các tiến trình đã đến tiến trình có thời gian xử lý (burst) ngắn nhất. " +
                 "Nếu bằng nhau thì ưu tiên tiến trình đến trước, rồi PID nhỏ hơn. Đã chạy là chạy đến hết (không ngắt quãng)."),
                ("Các chỉ số",
                 "Thời gian quay vòng (TAT) = Kết thúc − Đến        ·        Thời gian chờ = TAT − Burst\n" +
                 "Thời gian đáp ứng = lần chạy đầu − Đến        ·        Hiệu suất CPU = CPU bận / tổng thời gian"),
                ("Ưu và nhược điểm",
                 "+  Thời gian chờ trung bình thấp nhất trong các thuật toán không ngắt quãng.\n" +
                 "−  Tiến trình dài có thể bị “đói” (starvation) khi liên tục có tiến trình ngắn đến.\n" +
                 "−  Phải biết trước thời gian xử lý của từng tiến trình.")),
            MakeTeamPage()
        };
        pages[0].Visible = true;

        // trang chi tiết một người: ảnh + nội dung thực hiện; phủ lên vùng nội dung, có nút Quay lại
        var detail = new Panel
        {
            Location = new Point(pad, contentTop), Size = new Size(cw, contentH),
            BackColor = t.Surface, AutoScroll = true, Visible = false
        };
        openMember = idx =>
        {
            var m = people[idx];
            var accent = Theme.ProcColor(m.Pal);
            foreach (var pg in pages) pg.Visible = false;
            foreach (var old in detail.Controls.Cast<Control>().ToList()) { detail.Controls.Remove(old); old.Dispose(); }

            var back = new LuxButton { Text = "‹  Quay lại", Size = new Size(140, 40), Location = new Point(0, 4) };
            back.Click += (_, _) => { detail.Visible = false; pages[tabs.Selected].Visible = true; };
            var photo = new PhotoCircle
            {
                PersonName = m.Name, Accent = accent, Photo = LoadMemberPhoto(m.Key),
                Location = new Point(0, 62), Size = new Size(190, 190)
            };
            int tx = 214, tw = cw - tx - SystemInformation.VerticalScrollBarWidth - 4;
            var nm = new Label
            {
                Text = m.Name, AutoSize = true, Location = new Point(tx, 64),
                Font = new Font("Times New Roman", 24f, FontStyle.Bold),
                ForeColor = t.Text, BackColor = Color.Transparent
            };
            var rl = new Label
            {
                Text = m.Role, AutoSize = true, Location = new Point(tx, nm.Bottom + 2),
                Font = new Font("Times New Roman", 15f, FontStyle.Italic),
                ForeColor = Theme.Mix(accent, t.Text, 0.3), BackColor = Color.Transparent
            };
            var line = new Panel { BackColor = accent, Location = new Point(tx, rl.Bottom + 10), Size = new Size(tw, 2) };
            var hd = new Label
            {
                Text = "Nội dung thực hiện", AutoSize = true, Location = new Point(tx, line.Bottom + 10),
                Font = new Font("Times New Roman", 15f, FontStyle.Bold | FontStyle.Italic),
                ForeColor = t.Heading, BackColor = Color.Transparent
            };
            var bd = new Label
            {
                Text = m.Work, AutoSize = true, MaximumSize = new Size(tw, 0), Location = new Point(tx, hd.Bottom + 4),
                Font = new Font("Times New Roman", 13.5f),
                ForeColor = t.Text, BackColor = Color.Transparent
            };
            detail.Controls.AddRange(new Control[] { back, photo, nm, rl, line, hd, bd });
            detail.Visible = true;
            detail.BringToFront();
        };

        tabs.SelectedChanged += (_, _) =>
        {
            detail.Visible = false;
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == tabs.Selected;
        };

        var ok = new LuxButton { Text = "Đóng", Primary = true, Size = new Size(140, 46) };
        dlg.ClientSize = new Size(W, contentTop + contentH + 16 + ok.Height + 24);
        ok.Location = new Point(dlg.ClientSize.Width - ok.Width - pad, dlg.ClientSize.Height - ok.Height - 24);
        ok.Click += (_, _) => dlg.Close();

        var ver = new Label
        {
            Text = $"Phiên bản {AppVersion}   ·   C#  ·  Windows Forms  ·  .NET 10", AutoSize = true,
            Font = new Font("Times New Roman", 12.5f, FontStyle.Italic),
            ForeColor = t.Muted, BackColor = Color.Transparent
        };
        ver.Location = new Point(pad, ok.Top + (ok.Height - ver.PreferredHeight) / 2);

        dlg.Controls.AddRange(new Control[] { title, tabs, ver, ok });
        dlg.Controls.AddRange(pages);
        dlg.Controls.Add(detail);
        dlg.Controls.AddRange(extra.ToArray());
        dlg.AcceptButton = ok; dlg.CancelButton = ok;
        dlg.ShowDialog(this);
    }

    // ───────────────────────── Màu chữ & cuộn ─────────────────────────
    void PickTextColor()
    {
        using var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Theme.Current.Text };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Theme.SetTextColor(dlg.Color);
        ApplyTheme();
    }

    /// <summary>Rê chuột vào vùng nào thì chuyển focus cho panel cuộn (hoặc bảng nếu bảng tự cuộn) để lăn chuột hoạt động.</summary>
    void HookFocus(Control parent)
    {
        foreach (Control k in parent.Controls)
        {
            if (k is not ComboBox)
                k.MouseEnter += (_, _) =>
                {
                    if (gridProc.IsCurrentCellInEditMode || ActiveControl is ComboBox) return;
                    if (k is DataGridView g && g.Rows.Count > g.DisplayedRowCount(false)) g.Focus();
                    else body.Focus();
                };
            HookFocus(k);
        }
    }

    // ───────────────────────── Events ─────────────────────────
    void WireEvents()
    {
        btnPlay.Click += (_, _) => Play();
        btnPause.Click += (_, _) => DoPause();
        btnStop.Click += (_, _) => DoStop();
        btnStep.Click += (_, _) => DoStep();
        btnRunAll.Click += (_, _) => DoRunAll();
        btnClear.Click += (_, _) => { gridProc.Rows.Clear(); ClearResults(); };
        btnSample.Click += (_, _) => LoadSample();
        btnRandom.Click += (_, _) => LoadRandom();
        btnAdd.Click += (_, _) => AddProcess();
        btnRemove.Click += (_, _) => RemoveSelected();
        btnImport.Click += (_, _) => ImportFile();
        btnExport.Click += (_, _) => ExportCsv();
        btnTheme.Click += (_, _) => { dark = !dark; Theme.Current = dark ? Theme.Dark : Theme.Light; ApplyTheme(); };
        btnTextColor.Click += (_, _) => PickTextColor();
        btnTextReset.Click += (_, _) => { Theme.SetTextColor(null); ApplyTheme(); };
        btnAbout.Click += (_, _) => ShowAbout();

        gridProc.CellEndEdit += (_, e) =>
        {
            if (e.ColumnIndex == 0) return;
            int min = e.ColumnIndex == 1 ? 0 : 1;   // Arrival >= 0, Burst >= 1
            var cell = gridProc.Rows[e.RowIndex].Cells[e.ColumnIndex];
            cell.Value = Math.Max(min, ParseInt(cell.Value, min));
            Prepare(false);
        };

        ui.Tick += OnUiTick;
    }

    void OnUiTick(object? s, EventArgs e)
    {
        double dt = Math.Min(100, clock.Elapsed.TotalMilliseconds);
        clock.Restart();

        if (playing)
        {
            T += dt / MsPerUnit * Speeds[Math.Max(0, cbSpeed.SelectedIndex)];
            if (T >= gantt.Total) { T = gantt.Total; playing = false; UpdateButtons(); }
            shownT = T;
            PushTime();
        }
        else if (Math.Abs(T - shownT) > 1e-4)
        {
            // Step / Run all / Stop: thời điểm hiển thị trượt mượt tới đích (ease-out)
            double d = T - shownT;
            shownT = Math.Abs(d) < 0.02 ? T : shownT + d * 0.16;
            PushTime();
        }
        SyncRunningRow();
        UpdateStatus();
    }

    void Play()
    {
        if (!(hasResult && T > 0 && T < gantt.Total))
        {
            Prepare(false);
            if (!hasResult) return;
            T = 0;
        }
        playing = true;
        ApplyTime(); UpdateButtons();
    }

    /// <summary>Cập nhật thời điểm cho mọi khung nhìn. snap = nhảy ngay, không hoạt hình.</summary>
    void ApplyTime(bool snap = false)
    {
        if (snap || playing) shownT = T;
        PushTime();
    }

    void PushTime()
    {
        gantt.Progress = shownT; cpu.T = shownT; bars.T = shownT;
        gridRes.Invalidate();   // các ô Finish/TAT/Waiting/Response hiện dần khi tiến trình xong
    }

    void DoPause() { playing = false; UpdateButtons(); }
    void DoStop() { playing = false; T = 0; ApplyTime(); UpdateButtons(); }

    void DoStep()
    {
        if (!hasResult) return;
        playing = false;
        T = T >= gantt.Total ? 0 : Math.Floor(T + 1e-9) + 1;
        ApplyTime(); UpdateButtons();
    }

    void DoRunAll()
    {
        if (!hasResult) Prepare(false);
        if (!hasResult) return;
        playing = false; T = gantt.Total; ApplyTime(); UpdateButtons();
    }

    /// <summary>Phím tắt: Space = Play/Pause, → = Step, Home = Stop, End = Run all (tắt khi đang gõ vào bảng hoặc ô chọn).</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (ActiveControl is ComboBox || ActiveControl is DataGridView || gridProc.IsCurrentCellInEditMode)
            return base.ProcessCmdKey(ref msg, keyData);
        switch (keyData)
        {
            case Keys.Space: if (playing) DoPause(); else if (btnPlay.Enabled) Play(); return true;
            case Keys.Right: DoStep(); return true;
            case Keys.Home: DoStop(); return true;
            case Keys.End: DoRunAll(); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    void UpdateStatus()
    {
        string state = playing ? "Đang chạy" : T <= 0 ? "Sẵn sàng" : T >= gantt.Total ? "Đã xong" : "Tạm dừng";
        string info = hasResult
            ? $"Thuật toán: SJF    |    Số tiến trình: {last?.Table.Count ?? 0}    |    t = {(int)Math.Floor(Math.Min(shownT, gantt.Total))} / {gantt.Total}    |    {state}"
            : "Thuật toán: SJF    |    Chưa có tiến trình";
        status.Set(info, "Space  Chạy / Tạm dừng      →  Từng bước      Home  Dừng      End  Chạy hết");
    }

    void UpdateButtons()
    {
        btnPlay.Enabled = !playing && hasResult;
        btnPause.Enabled = playing;
        btnStep.Enabled = btnStop.Enabled = btnRunAll.Enabled = hasResult;
        btnExport.Enabled = hasResult;
    }

    void SyncRunningRow()
    {
        int pid = cpu.RunningPid;
        if (pid == lastRun) return;
        lastRun = pid;
        gridRes.ClearSelection();
        if (pid < 0) return;
        foreach (DataGridViewRow r in gridRes.Rows)
            if (Convert.ToString(r.Cells[0].Value) == "P" + pid) { r.Selected = true; break; }
    }

    // ───────────────────────── Data ─────────────────────────
    static int ParseInt(object? v, int fallback) => int.TryParse(Convert.ToString(v), out var x) ? x : fallback;

    void LoadProcs(IEnumerable<Proc> list)
    {
        gridProc.Rows.Clear();
        foreach (var p in list) AddRow(p.Id, p.Arrival, p.Burst);
        Prepare(false);
    }

    void AddRow(int id, int arr, int bur)
    {
        int i = gridProc.Rows.Add(id, arr, bur);
        var s = gridProc.Rows[i].Cells[0].Style;
        s.ForeColor = Theme.ProcColor(id);
        s.Font = new Font("Times New Roman", 14.5f, FontStyle.Bold);
    }

    void LoadSample() => LoadProcs(new[]
    {
        new Proc { Id = 1, Arrival = 0, Burst = 5 },
        new Proc { Id = 2, Arrival = 1, Burst = 3 },
        new Proc { Id = 3, Arrival = 2, Burst = 8 },
        new Proc { Id = 4, Arrival = 3, Burst = 6 },
    });

    void LoadRandom()
    {
        var rnd = new Random();
        int n = rnd.Next(3, 7);
        LoadProcs(Enumerable.Range(1, n).Select(i => new Proc
        { Id = i, Arrival = rnd.Next(0, 8), Burst = rnd.Next(1, 10) }));
    }

    void AddProcess()
    {
        int next = 1;
        foreach (DataGridViewRow r in gridProc.Rows) next = Math.Max(next, ParseInt(r.Cells[0].Value, 0) + 1);
        AddRow(next, 0, 3);
        Prepare(false);
    }

    void RemoveSelected()
    {
        foreach (var r in gridProc.SelectedRows.Cast<DataGridViewRow>().ToList()) gridProc.Rows.Remove(r);
        Prepare(false);
    }

    List<Proc> ReadProcs()
    {
        var list = new List<Proc>();
        foreach (DataGridViewRow r in gridProc.Rows)
            list.Add(new Proc
            {
                Id = ParseInt(r.Cells[0].Value, 1),
                Arrival = Math.Max(0, ParseInt(r.Cells[1].Value, 0)),
                Burst = Math.Max(1, ParseInt(r.Cells[2].Value, 1))
            });
        return list;
    }

    static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    // ───────────────────────── Import ─────────────────────────
    /// <summary>
    /// Đọc dữ liệu đầu vào từ file .csv / .txt / .tsv. Mỗi dòng một tiến trình:
    ///   PID, Đến, Burst   (hoặc chỉ  Đến, Burst  — khi đó PID tự đánh số)
    /// Phân cách bằng dấu phẩy, chấm phẩy, Tab hoặc khoảng trắng; "P1" hay "1" đều được.
    /// Dòng trống, dòng bắt đầu bằng # hoặc //, dòng tiêu đề (không chứa số) và dòng "Average" được bỏ qua,
    /// nên file do nút Export CSV xuất ra có thể Import lại trực tiếp.
    /// </summary>
    static List<Proc> ParseProcessLines(string[] lines, out List<string> errors)
    {
        errors = new List<string>();
        var list = new List<Proc>();
        var seen = new HashSet<int>();
        var sep = new[] { ',', ';', '\t', ' ' };

        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i].Trim();
            int ln = i + 1;
            if (raw.Length == 0 || raw.StartsWith('#') || raw.StartsWith("//")) continue;

            var parts = raw.Split(sep, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || parts[0].Equals("Average", StringComparison.OrdinalIgnoreCase)) continue;
            if (!raw.Any(char.IsDigit))   // dòng tiêu đề: PID, Arrival, Burst ...
            {
                if (list.Count == 0) continue;
                errors.Add($"Dòng {ln}: không có số liệu ({raw})");
                continue;
            }
            if (parts.Length < 2) { errors.Add($"Dòng {ln}: thiếu dữ liệu, cần PID, Đến, Burst"); continue; }

            string sPid = "", sArr, sBur;
            if (parts.Length == 2) { sArr = parts[0]; sBur = parts[1]; }
            else { sPid = parts[0].TrimStart('P', 'p'); sArr = parts[1]; sBur = parts[2]; }

            int pid = 0;
            bool autoPid = parts.Length == 2;
            if (!autoPid && !(int.TryParse(sPid, out pid) && pid >= 1))
            { errors.Add($"Dòng {ln}: PID \"{parts[0]}\" không hợp lệ (cần số nguyên ≥ 1)"); continue; }
            if (!int.TryParse(sArr, out int arr) || arr < 0)
            { errors.Add($"Dòng {ln}: Đến \"{sArr}\" không hợp lệ (cần số nguyên ≥ 0)"); continue; }
            if (!int.TryParse(sBur, out int bur) || bur < 1)
            { errors.Add($"Dòng {ln}: Burst \"{sBur}\" không hợp lệ (cần số nguyên ≥ 1)"); continue; }
            if (arr > MaxImportValue || bur > MaxImportValue)
            { errors.Add($"Dòng {ln}: giá trị quá lớn (tối đa {MaxImportValue})"); continue; }

            if (autoPid) { pid = 1; while (seen.Contains(pid)) pid++; }
            else if (seen.Contains(pid)) { errors.Add($"Dòng {ln}: PID P{pid} bị trùng"); continue; }
            if (list.Count >= MaxImportRows)
            { errors.Add($"Dòng {ln}: vượt quá {MaxImportRows} tiến trình, bỏ qua phần còn lại"); break; }

            seen.Add(pid);
            list.Add(new Proc { Id = pid, Arrival = arr, Burst = bur });
        }
        return list;
    }

    static string JoinErrors(List<string> errors, int max = 8)
    {
        var shown = errors.Take(max).ToList();
        if (errors.Count > max) shown.Add($"... và {errors.Count - max} lỗi khác");
        return string.Join("\n", shown);
    }

    void ImportFile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Nhập tiến trình từ file",
            Filter = "Danh sách tiến trình (*.csv;*.txt;*.tsv)|*.csv;*.txt;*.tsv|Tất cả các tệp (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        string[] lines;
        try { lines = File.ReadAllLines(dlg.FileName); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không đọc được file:\n" + ex.Message, "Nhập file", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var procs = ParseProcessLines(lines, out var errors);
        if (procs.Count == 0)
        {
            string detail = errors.Count > 0 ? "\n\n" + JoinErrors(errors) : "";
            MessageBox.Show(this,
                "Không tìm thấy tiến trình hợp lệ trong file." + detail +
                "\n\nMỗi dòng một tiến trình, ví dụ:\nP1, 0, 5\nP2, 1, 3",
                "Nhập file", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (errors.Count > 0)
        {
            var ans = MessageBox.Show(this,
                $"Có {errors.Count} dòng không hợp lệ (sẽ bị bỏ qua):\n\n{JoinErrors(errors)}\n\nVẫn nhập {procs.Count} tiến trình hợp lệ?",
                "Nhập file", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (ans != DialogResult.Yes) return;
        }

        LoadProcs(procs);   // thay toàn bộ bảng Processes bằng dữ liệu từ file, tính lại kết quả
        Play();             // chạy mô phỏng luôn
    }

    void ExportCsv()
    {
        if (last == null) return;
        using var dlg = new SaveFileDialog { Filter = "Tệp CSV (*.csv)|*.csv", FileName = "sjf-scheduling.csv" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var sb = new StringBuilder();
        sb.AppendLine("PID,Arrival,Burst,Completion,Turnaround,Waiting,Response");
        foreach (var x in last.Table)
            sb.AppendLine($"P{x.Id},{x.Arrival},{x.Burst},{x.Completion},{x.Turnaround},{x.Waiting},{x.Response}");
        sb.AppendLine($"Average,,,,{F(last.AvgTurnaround)},{F(last.AvgWaiting)},{F(last.AvgResponse)}");
        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
    }

    // ───────────────────────── Simulation ─────────────────────────
    void ClearResults()
    {
        playing = false; T = 0; hasResult = false; last = null; lastRun = -2;
        gridRes.Rows.Clear();
        gantt.Set(new List<Segment>(), 0);
        cpu.SetData(new List<ProcResult>(), new List<Segment>(), 0);
        bars.SetData(new List<ProcResult>());
        avgFooter.SetValues(null);
        foreach (var c in statCards) c.ClearValue();
        ApplyTime(true); UpdateButtons();
    }

    /// <summary>Tính lại kết quả từ bảng tiến trình. keepTime = giữ nguyên thời điểm đang phát.</summary>
    void Prepare(bool keepTime)
    {
        var procs = ReadProcs();
        if (procs.Count == 0) { ClearResults(); return; }

        var r = Scheduler.Run(procs);
        last = r; hasResult = true; lastRun = -2;

        gridRes.Rows.Clear();
        foreach (var x in r.Table)
        {
            int i = gridRes.Rows.Add("P" + x.Id, x.Arrival, x.Burst, x.Completion, x.Turnaround, x.Waiting, x.Response);
            var s = gridRes.Rows[i].Cells[0].Style;
            s.ForeColor = Theme.ProcColor(x.Id);
            s.Font = new Font("Times New Roman", 14.5f, FontStyle.Bold);
        }

        avgFooter.SetValues(new[]
        {
            r.Table.Average(x => x.Arrival), r.Table.Average(x => x.Burst), r.Table.Average(x => x.Completion),
            r.Table.Average(x => x.Turnaround), r.Table.Average(x => x.Waiting), r.Table.Average(x => x.Response)
        });

        sWt.SetTarget(r.AvgWaiting); sTat.SetTarget(r.AvgTurnaround);
        sRt.SetTarget(r.AvgResponse); sUtil.SetTarget(r.CpuUtilization);

        int total = r.Gantt[^1].End;
        gantt.Set(r.Gantt, total);
        cpu.SetData(r.Table, r.Gantt, total);
        bars.SetData(r.Table);

        if (keepTime) T = Math.Min(T, total);
        else { playing = false; T = total; }
        ApplyTime(true); UpdateButtons();
    }

    // thuật ngữ tiếng Anh đi kèm tiêu đề cột (chữ chính là tiếng Việt)
    static readonly Dictionary<string, string> ViHeader = new()
    {
        
    };

    static void DrawBottomLine(DataGridViewCellPaintingEventArgs e, Theme th)
    {
        using var lb = new SolidBrush(th.Border);
        e.Graphics!.FillRectangle(lb, e.CellBounds.Left, e.CellBounds.Bottom - 3, e.CellBounds.Width, 3);
    }

    /// <summary>Đường kẻ dày 3 px cho bảng (DataGridView chỉ cho 1 px); tiêu đề cột tự thu nhỏ chữ nếu cột hẹp để không bị cắt.</summary>
    static void GridCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (sender is not DataGridView || e.ColumnIndex < 0 || e.Graphics == null) return;
        var th = Theme.Current;
        var b = e.CellBounds;
        if (e.RowIndex < 0)   // tiêu đề cột: dòng tiếng Việt đậm + thuật ngữ tiếng Anh nhỏ bên dưới
        {
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);
            string main = Convert.ToString(e.Value) ?? "";
            using var mf = Gfx.Fit(e.Graphics, main, 14f, FontStyle.Bold, b.Width - 8);
            e.Graphics.Center(main, mf, new Rectangle(b.X, b.Y + 3, b.Width, 26), th.Heading);
        }
        else e.Paint(e.ClipBounds, e.PaintParts);
        DrawBottomLine(e, th);
        e.Handled = true;
    }

    /// <summary>Bảng Results: ô kết quả của tiến trình chưa xong hiện "—" rồi sáng dần lên khi tiến trình hoàn thành.</summary>
    void ResCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex >= 0 && e.ColumnIndex >= 3 && e.Graphics != null && last != null && e.RowIndex < last.Table.Count)
        {
            double k = shownT >= last.Table[e.RowIndex].Completion ? 1 : 0;
            if (k < 1)
            {
                var th = Theme.Current;
                var st = e.CellStyle!;
                bool sel = (e.State & DataGridViewElementStates.Selected) != 0;
                var bg = sel ? st.SelectionBackColor : st.BackColor;
                var fg = sel ? st.SelectionForeColor : st.ForeColor;
                e.Paint(e.ClipBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
                string txt = "—";
                var col = Theme.Mix(bg, fg, 0.3);
                var b = e.CellBounds;
                TextRenderer.DrawText(e.Graphics, txt, st.Font ?? gridRes.Font, new Rectangle(b.X, b.Y, b.Width, b.Height - 3), col,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                DrawBottomLine(e, th);
                e.Handled = true;
                return;
            }
        }
        GridCellPainting(sender, e);
    }

    // ───────────────────────── Theme ─────────────────────────
    void ApplyTheme()
    {
        var t = Theme.Current;
        SuspendLayout();
        BackColor = t.Bg;
        ApplyTo(this, t);
        StyleGrid(gridProc, t, Theme.ProcColor(1));
        StyleGrid(gridRes, t, Theme.ProcColor(3));
        btnTheme.Text = dark ? "Chế độ sáng" : "Chế độ tối";
        btnTextColor.Swatch = t.Text;
        foreach (DataGridViewRow r in gridProc.Rows)
            r.Cells[0].Style.ForeColor = Theme.ProcColor(ParseInt(r.Cells[0].Value, 1));
        ResumeLayout(true);
        if (hasResult) Prepare(true);   // vẽ lại theo màu mới, giữ nguyên thời điểm đang chạy
        Invalidate(true);
    }

    static void ApplyTo(Control parent, Theme t)
    {
        foreach (Control c in parent.Controls)
        {
            switch (c)
            {
                case Card: break;
                case Label l:
                    l.ForeColor = (l.Tag as string) switch { "gold" => t.Heading, "text" => t.Text, _ => t.Muted };
                    break;
                case ComboBox:
                    c.BackColor = t.Surface2; c.ForeColor = t.Text;
                    break;
                case LuxButton or StatCard or GanttPanel or CpuView or BarChartView or StatusBarView or DualLabel or AvgFooter:
                    c.Invalidate();
                    break;
                case DataGridView: break;
                case Panel:   // gồm cả TableLayoutPanel
                    c.BackColor = (c.Tag as string) == "transparent" ? Color.Transparent : t.Bg;
                    break;
            }
            ApplyTo(c, t);
        }
    }

    static void StyleGrid(DataGridView g, Theme t, Color accent)
    {
        g.EnableHeadersVisualStyles = false;
        g.BackgroundColor = t.Surface;
        g.GridColor = t.Border;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = 56;
        g.RowTemplate.Height = 36;
        foreach (DataGridViewRow r in g.Rows) r.Height = 36;

        var h = g.ColumnHeadersDefaultCellStyle;
        var hb = Theme.Mix(accent, t.Surface, 0.88);   // tiêu đề cột tô nhạt theo màu của thẻ
        h.BackColor = hb; h.ForeColor = t.Heading;
        h.SelectionBackColor = hb; h.SelectionForeColor = t.Heading;
        h.Font = new Font("Times New Roman", 14f, FontStyle.Bold);
        h.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var d = g.DefaultCellStyle;
        d.BackColor = t.Surface; d.ForeColor = t.Text;
        d.SelectionBackColor = Theme.Mix(t.Gold, t.Surface, 0.86); d.SelectionForeColor = t.Heading;   // dòng đang chọn / đang chạy
        d.Font = new Font("Times New Roman", 14.5f);
        d.Alignment = DataGridViewContentAlignment.MiddleCenter;
    }
}
