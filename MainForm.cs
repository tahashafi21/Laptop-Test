using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Text.Json;

namespace LaptopInspector;

public sealed class MainForm : Form
{
    private readonly Color _background = Color.FromArgb(13, 18, 27);
    private readonly Color _surface = Color.FromArgb(23, 31, 44);
    private readonly Color _surfaceLight = Color.FromArgb(31, 42, 59);
    private readonly Color _accent = Color.FromArgb(91, 211, 178);
    private readonly Color _muted = Color.FromArgb(151, 166, 187);
    private readonly Panel _content = new();
    private readonly Label _pageTitle = new();
    private readonly Label _subtitle = new();
    private readonly System.Windows.Forms.Timer _monitorTimer = new() { Interval = 1800 };
    private readonly List<InfoRow> _rows = new();
    private readonly List<InfoRow> _events = new();
    private readonly List<CheckBox> _checklist = new();
    private readonly List<(Label Value, Label Note)> _metricLabels = new();
    private readonly List<TelemetryChart> _charts = new();
    private InspectionReport _report = new();
    private TelemetrySnapshot? _latestTelemetry;
    private bool _telemetryBusy;
    private string _currentPage = "Dashboard";
    private int _score;

    public MainForm()
    {
        Text = "Laptop Inspector 3.0";
        Width = 1420;
        Height = 900;
        MinimumSize = new Size(1120, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);
        BuildShell();
        ShowDashboard();
        _monitorTimer.Tick += async (_, _) => await RefreshTelemetryAsync();
        _monitorTimer.Start();
        LoadInventory();
    }

    private Button MakeButton(string text, Action action, bool primary = false, int width = 190)
    {
        var button = new Button
        {
            Text = text,
            Width = width,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Color.FromArgb(34, 105, 91) : _surfaceLight,
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            Margin = new Padding(5),
            Font = new Font("Segoe UI Semibold", 9.2f)
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(54, 70, 91);
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(42, 125, 108) : Color.FromArgb(43, 58, 79);
        button.Click += (_, _) => action();
        return button;
    }

    private void BuildShell()
    {
        var sidebar = new Panel { Dock = DockStyle.Left, Width = 232, BackColor = Color.FromArgb(18, 25, 36), Padding = new Padding(14) };
        var logo = new Label
        {
            Text = "LAPTOP\nINSPECTOR",
            Dock = DockStyle.Top,
            Height = 92,
            Font = new Font("Segoe UI", 21, FontStyle.Bold),
            ForeColor = _accent,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var nav = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 5, 0, 0) };
        AddNav(nav, "Dashboard", ShowDashboard);
        AddNav(nav, "Live monitor", ShowMonitor);
        AddNav(nav, "Hardware inventory", ShowInventory);
        AddNav(nav, "Battery & SSD", ShowStorageBattery);
        AddNav(nav, "Display & keyboard", ShowDisplayAndKeyboard);
        AddNav(nav, "Diagnostics & tests", ShowTests);
        AddNav(nav, "Errors & security", ShowErrorsSecurity);
        AddNav(nav, "Compare laptops", ShowCompare);
        AddNav(nav, "Reports", ShowReports);
        AddNav(nav, "Physical checklist", ShowChecklist);
        sidebar.Controls.Add(nav);
        sidebar.Controls.Add(logo);

        var main = new Panel { Dock = DockStyle.Fill, BackColor = _background };
        var header = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = _background, Padding = new Padding(24, 16, 24, 8) };
        _pageTitle.Text = "Dashboard";
        _pageTitle.Font = new Font("Segoe UI Semibold", 23, FontStyle.Bold);
        _pageTitle.ForeColor = Color.White;
        _pageTitle.AutoSize = true;
        _pageTitle.Location = new Point(24, 9);
        _subtitle.Text = "Portable Windows diagnostics • Hardware overview";
        _subtitle.ForeColor = _muted;
        _subtitle.AutoSize = true;
        _subtitle.Location = new Point(27, 52);
        var tools = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 420, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(5, 12, 0, 0) };
        tools.Controls.Add(MakeButton("Refresh scan", LoadInventory, true, 135));
        tools.Controls.Add(MakeButton("Export PDF", ExportPdf, false, 115));
        tools.Controls.Add(MakeButton("Export HTML", ExportHtml, false, 120));
        header.Controls.Add(_pageTitle);
        header.Controls.Add(_subtitle);
        header.Controls.Add(tools);
        _content.Dock = DockStyle.Fill;
        _content.BackColor = _background;
        _content.Padding = new Padding(24, 4, 24, 20);
        main.Controls.Add(_content);
        main.Controls.Add(header);
        Controls.Add(main);
        Controls.Add(sidebar);
    }

    private void AddNav(FlowLayoutPanel nav, string text, Action action)
    {
        var button = MakeButton(text, action, false, 194);
        button.Height = 42;
        button.TextAlign = ContentAlignment.MiddleLeft;
        button.Padding = new Padding(12, 0, 0, 0);
        nav.Controls.Add(button);
    }

    private void SetPage(string title, string subtitle)
    {
        _currentPage = title;
        _pageTitle.Text = title;
        _subtitle.Text = subtitle;
        foreach (Control child in _content.Controls.Cast<Control>().ToList())
        {
            _content.Controls.Remove(child);
            child.Dispose();
        }
        _metricLabels.Clear();
        _charts.Clear();
    }

    private Panel NewSurface(string? title = null, string? description = null)
    {
        var panel = new Panel { BackColor = _surface, Padding = new Padding(16), Margin = new Padding(6) };
        if (!string.IsNullOrWhiteSpace(title))
        {
            var heading = new Label { Text = title, AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 11.5f, FontStyle.Bold), Location = new Point(16, 12) };
            panel.Controls.Add(heading);
            if (!string.IsNullOrWhiteSpace(description))
                panel.Controls.Add(new Label { Text = description, AutoSize = true, MaximumSize = new Size(350, 48), ForeColor = _muted, Font = new Font("Segoe UI", 8.5f), Location = new Point(16, 37) });
        }
        return panel;
    }

    private Panel CreateMetricCard(string caption, string key, string note)
    {
        var card = NewSurface();
        var label = new Label { Text = caption.ToUpperInvariant(), AutoSize = true, ForeColor = _muted, Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold), Location = new Point(14, 12) };
        var value = new Label { Text = "—", AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 22, FontStyle.Bold), Location = new Point(14, 37) };
        var sub = new Label { Text = note, AutoSize = true, ForeColor = _muted, Font = new Font("Segoe UI", 8.2f), Location = new Point(16, 77) };
        card.Controls.Add(label); card.Controls.Add(value); card.Controls.Add(sub);
        _metricLabels.Add((value, sub));
        card.Tag = key;
        return card;
    }

    private DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = _surface,
            BorderStyle = BorderStyle.None,
            GridColor = Color.FromArgb(48, 61, 79),
            EnableHeadersVisualStyles = false,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(34, 46, 63);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9, FontStyle.Bold);
        grid.DefaultCellStyle.BackColor = _surface;
        grid.DefaultCellStyle.ForeColor = Color.White;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(39, 77, 77);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.RowTemplate.Height = 34;
        grid.Columns.Add("Category", "Category");
        grid.Columns.Add("Item", "Item");
        grid.Columns.Add("Value", "Value");
        grid.Columns.Add("Status", "Status");
        grid.Columns.Add("Notes", "Notes");
        grid.Columns[0].FillWeight = 80;
        grid.Columns[1].FillWeight = 115;
        grid.Columns[2].FillWeight = 175;
        grid.Columns[3].FillWeight = 55;
        grid.Columns[4].FillWeight = 150;
        return grid;
    }

    private static void AddRows(DataGridView grid, IEnumerable<InfoRow> rows)
    {
        grid.Rows.Clear();
        foreach (var row in rows)
        {
            int index = grid.Rows.Add(row.Category, row.Item, row.Value, row.Status, row.Notes);
            if (row.Status.Equals("Bad", StringComparison.OrdinalIgnoreCase)) grid.Rows[index].DefaultCellStyle.ForeColor = Color.Salmon;
            else if (row.Status.Equals("Warning", StringComparison.OrdinalIgnoreCase) || row.Status.Equals("Check", StringComparison.OrdinalIgnoreCase)) grid.Rows[index].DefaultCellStyle.ForeColor = Color.Khaki;
            else if (row.Status.Equals("Good", StringComparison.OrdinalIgnoreCase)) grid.Rows[index].DefaultCellStyle.ForeColor = Color.LightGreen;
        }
    }

    private async void LoadInventory()
    {
        if (!IsHandleCreated) return;
        _subtitle.Text = "Scanning local hardware inventory…";
        UseWaitCursor = true;
        try
        {
            var rows = await Task.Run(Diagnostics.GetAll);
            _rows.Clear(); _rows.AddRange(rows);
            _score = CalculateScore(_rows);
            _report = CreateReport();
            _subtitle.Text = $"Inventory updated {DateTime.Now:G} • {_rows.Count} data points";
            if (_currentPage == "Dashboard") ShowDashboard();
            else if (_currentPage == "Hardware inventory") ShowInventory();
            else if (_currentPage == "Battery & SSD") ShowStorageBattery();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Scan failed", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { UseWaitCursor = false; }
    }

    private async Task RefreshTelemetryAsync()
    {
        if (_telemetryBusy || IsDisposed) return;
        _telemetryBusy = true;
        try
        {
            var sample = await Task.Run(Diagnostics.GetTelemetry);
            if (IsDisposed) return;
            _latestTelemetry = sample;
            foreach (var chart in _charts) chart.AddSample(sample.CpuPercent, sample.RamPercent);
            UpdateMetricLabels();
        }
        catch { }
        finally { _telemetryBusy = false; }
    }

    private void UpdateMetricLabels()
    {
        if (_latestTelemetry == null) return;
        var sample = _latestTelemetry;
        foreach (var item in _metricLabels)
        {
            switch (Convert.ToString(item.Value.Parent?.Tag) ?? "")
            {
                case "CPU": item.Value.Text = FormatPercent(sample.CpuPercent); break;
                case "GPU": item.Value.Text = FormatPercent(sample.GpuPercent); break;
                case "RAM": item.Value.Text = FormatPercent(sample.RamPercent); item.Note.Text = sample.RamUsedGb.HasValue && sample.RamTotalGb.HasValue ? $"{sample.RamUsedGb:0.0} / {sample.RamTotalGb:0.0} GB used" : "Memory usage"; break;
                case "CPU TEMP": item.Value.Text = FormatTemperature(sample.CpuTemperatureC); break;
                case "GPU TEMP": item.Value.Text = FormatTemperature(sample.GpuTemperatureC); break;
            }
        }
    }

    private static string FormatPercent(double? value) => value.HasValue ? $"{value.Value:0}%" : "N/A";
    private static string FormatTemperature(double? value) => value.HasValue ? $"{value.Value:0} °C" : "N/A";

    private void AddLiveCards(FlowLayoutPanel panel, bool includeTemps)
    {
        panel.Controls.Add(CreateMetricCard("CPU usage", "CPU", "Total processor utilization"));
        panel.Controls.Add(CreateMetricCard("GPU usage", "GPU", "3D engine • Windows counters"));
        panel.Controls.Add(CreateMetricCard("Memory usage", "RAM", "Physical memory in use"));
        if (includeTemps)
        {
            panel.Controls.Add(CreateMetricCard("CPU temperature", "CPU TEMP", "Hardware sensor dependent"));
            panel.Controls.Add(CreateMetricCard("GPU temperature", "GPU TEMP", "Hardware sensor dependent"));
        }
        UpdateMetricLabels();
    }

    private TelemetryChart MakeChart()
    {
        var chart = new TelemetryChart { Dock = DockStyle.None, Margin = new Padding(5) };
        _charts.Add(chart);
        return chart;
    }

    private void ShowDashboard()
    {
        SetPage("Dashboard", "Live system health and laptop inspection summary");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = _background };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 124));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        var cards = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, BackColor = _background, Padding = new Padding(0, 2, 0, 2) };
        cards.Controls.Add(CreateMetricCard("CPU usage", "CPU", "Live total utilization"));
        cards.Controls.Add(CreateMetricCard("GPU usage", "GPU", "3D engine utilization"));
        cards.Controls.Add(CreateMetricCard("RAM usage", "RAM", "Physical memory in use"));
        var scoreCard = NewSurface("Inspection score", "Heuristic indicator, not a certified grade");
        var scoreLabel = new Label { Text = _rows.Count == 0 ? "—" : $"{_score}/100", AutoSize = true, ForeColor = _accent, Font = new Font("Segoe UI Semibold", 24, FontStyle.Bold), Location = new Point(16, 58) };
        scoreCard.Controls.Add(scoreLabel);
        cards.Controls.Add(scoreCard);
        layout.Controls.Add(cards, 0, 0);

        var chartPanel = NewSurface("Real-time performance", "CPU and RAM history • samples collected while the app is open");
        var chart = MakeChart(); chart.Location = new Point(10, 58); chart.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right; chart.Size = new Size(700, 160); chartPanel.Controls.Add(chart);
        layout.Controls.Add(chartPanel, 0, 1);

        var bottom = NewSurface("Key hardware findings", "Refresh the scan to update inventory and the estimated score");
        var grid = CreateGrid(); grid.Dock = DockStyle.None; grid.Location = new Point(10, 54); grid.Size = new Size(700, 200); grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        bottom.Controls.Add(grid);
        AddRows(grid, _rows.Where(x => new[] { "Device", "CPU", "Memory", "Graphics", "Battery", "SSD SMART" }.Contains(x.Category)).Take(18));
        layout.Controls.Add(bottom, 0, 2);
        _content.Controls.Add(layout);
        UpdateMetricLabels();
    }

    private void ShowMonitor()
    {
        SetPage("Live monitor", "Live CPU, GPU and memory utilization; temperatures depend on exposed hardware sensors");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = _background };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 145));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var cards = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, BackColor = _background };
        AddLiveCards(cards, true);
        layout.Controls.Add(cards, 0, 0);
        var chartPanel = NewSurface("Utilization history", "Live CPU and RAM percentages; GPU usage is shown in the metric card");
        var chart = MakeChart(); chart.Location = new Point(12, 58); chart.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right; chart.Size = new Size(800, 360); chartPanel.Controls.Add(chart);
        var note = new Label { Text = "Temperature availability: Windows does not expose every CPU/GPU sensor universally. N/A means no supported sensor provider was found. Optional LibreHardwareMonitor/OpenHardwareMonitor WMI data is used when available.", ForeColor = _muted, AutoSize = false, Height = 44, Dock = DockStyle.Bottom, Padding = new Padding(8) };
        chartPanel.Controls.Add(note);
        layout.Controls.Add(chartPanel, 0, 1);
        _content.Controls.Add(layout);
        UpdateMetricLabels();
    }

    private void ShowInventory() => ShowInventory("All");

    private void ShowInventory(string category)
    {
        SetPage("Hardware inventory", "Detected hardware, firmware, Windows and device information");
        var root = new Panel { Dock = DockStyle.Fill, BackColor = _background };
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, BackColor = _background, WrapContents = false };
        foreach (string value in new[] { "All", "Device", "CPU", "Graphics", "Memory", "Storage", "SSD SMART", "Display EDID", "Battery", "Security", "BIOS", "System", "Network" })
            filters.Controls.Add(MakeButton(value, () => { ShowInventory(value); }, value == category, 96));
        var grid = CreateGrid(); grid.Dock = DockStyle.Fill;
        root.Controls.Add(grid); root.Controls.Add(filters);
        _content.Controls.Add(root);
        AddRows(grid, _rows.Where(x => category == "All" || x.Category.Equals(category, StringComparison.OrdinalIgnoreCase)));
    }

    private void ShowStorageBattery()
    {
        SetPage("Battery & SSD", "Battery condition estimates, SSD reliability counters and short user-approved storage checks");
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = _background };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = _background };
        actions.Controls.Add(MakeButton("Generate battery report", OpenBatteryReport, true, 195));
        actions.Controls.Add(MakeButton("Run SSD quick test", RunStorageTest, false, 170));
        actions.Controls.Add(MakeButton("Refresh SMART data", LoadInventory, false, 170));
        var hint = new Label { Text = "The storage test writes and deletes a temporary 64 MB file on the system temp drive. It is not a full SSD endurance or manufacturer diagnostic.", ForeColor = _muted, AutoSize = true, Margin = new Padding(10, 14, 0, 0) };
        actions.Controls.Add(hint);
        root.Controls.Add(actions, 0, 0);
        var grid = CreateGrid(); root.Controls.Add(grid, 0, 1);
        _content.Controls.Add(root);
        AddRows(grid, _rows.Where(x => x.Category is "Battery" or "SSD SMART" or "Storage"));
    }

    private void ShowDisplayAndKeyboard()
    {
        SetPage("Display & keyboard", "Visual panel inspection tools and keyboard input tester");
        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = _background, Padding = new Padding(8) };
        var display = NewSurface("Display test patterns", "Show solid colors to help visually identify dead or stuck pixels");
        display.Size = new Size(820, 135);
        var colors = new FlowLayoutPanel { Location = new Point(10, 62), Size = new Size(780, 54), WrapContents = true };
        foreach (var color in new[] { Color.Black, Color.White, Color.Red, Color.Lime, Color.Blue, Color.Cyan, Color.Magenta, Color.Yellow, Color.Gray })
            colors.Controls.Add(MakeButton(color.Name, () => OpenColor(color), false, 78));
        display.Controls.Add(colors); root.Controls.Add(display);
        var keyboard = NewSurface("Keyboard tester", "Detects key events; does not measure mechanical wear or key travel");
        keyboard.Size = new Size(820, 120);
        keyboard.Controls.Add(MakeButton("Open keyboard tester", ShowKeyboard, true, 210));
        keyboard.Controls[keyboard.Controls.Count - 1].Location = new Point(16, 64);
        root.Controls.Add(keyboard);
        var grid = CreateGrid(); grid.Dock = DockStyle.None; grid.Size = new Size(820, 180); AddRows(grid, _rows.Where(x => x.Category == "Display EDID"));
        var displayInfo = NewSurface("Detected display", "EDID details only; gamut and brightness require external measurement");
        displayInfo.Size = new Size(850, 230); grid.Location = new Point(10, 54); grid.Size = new Size(820, 160); grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right; displayInfo.Controls.Add(grid); root.Controls.Add(displayInfo);
        _content.Controls.Add(root);
    }

    private void OpenColor(Color color)
    {
        var form = new Form { WindowState = FormWindowState.Maximized, FormBorderStyle = FormBorderStyle.None, BackColor = color, KeyPreview = true, TopMost = true, Text = "Display color test" };
        var label = new Label { Text = "Click or press ESC / ENTER / SPACE to close", AutoSize = true, BackColor = Color.Transparent, ForeColor = color.GetBrightness() > .5 ? Color.Black : Color.White, Location = new Point(18, 18) };
        form.Controls.Add(label);
        form.KeyDown += (_, e) => { if (e.KeyCode is Keys.Escape or Keys.Enter or Keys.Space) form.Close(); };
        form.Click += (_, _) => form.Close();
        form.ShowDialog(this);
    }

    private void ShowKeyboard()
    {
        using var form = new Form { Text = "Keyboard tester", Width = 720, Height = 540, StartPosition = FormStartPosition.CenterParent, BackColor = _background, ForeColor = Color.White };
        var instruction = new Label { Text = "Click inside the area, then press keys. ESC closes this window; Backspace clears the log.", Dock = DockStyle.Top, Height = 44, ForeColor = _muted, Padding = new Padding(12, 10, 0, 0) };
        var box = new TextBox { Multiline = true, ReadOnly = true, Font = new Font("Consolas", 13), BackColor = _surface, ForeColor = Color.LightGreen, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
        form.Controls.Add(box); form.Controls.Add(instruction);
        box.Text = "Focus this area and test each key.\r\n";
        box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { form.Close(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Back) { box.Clear(); e.SuppressKeyPress = true; }
            else { box.AppendText($"{e.KeyCode}  |  KeyCode={(int)e.KeyCode}\r\n"); e.SuppressKeyPress = true; }
        };
        form.Shown += (_, _) => box.Focus();
        form.ShowDialog(this);
    }

    private void ShowTests()
    {
        SetPage("Diagnostics & tests", "Short, bounded tests. Each load-producing test requires a separate confirmation.");
        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoScroll = true, BackColor = _background, Padding = new Padding(6) };
        AddTestCard(root, "CPU quick load", "Runs a short arithmetic workload for up to 6 seconds.", "Run CPU test", RunCpuTest);
        AddTestCard(root, "RAM pattern check", "Allocates up to 32 MB and verifies two memory patterns. Not a full offline RAM test.", "Run RAM check", RunRamTest);
        AddTestCard(root, "SSD sequential check", "Writes, reads and deletes a 64 MB temporary file on the system temp drive.", "Run SSD check", RunStorageTest);
        AddTestCard(root, "Battery health", "Reviews firmware capacity data and creates the Windows battery report. No forced deep-discharge cycle.", "Check battery", OpenBatteryReport);
        AddTestCard(root, "Display panel", "Opens fullscreen solid colors for manual pixel inspection.", "Open display test", ShowDisplayAndKeyboard);
        AddTestCard(root, "Windows memory diagnostic", "Starts the Windows diagnostic utility; it may require a restart.", "Launch mdsched", LaunchWindowsMemoryTest);
        var note = new Label { Text = "No automatic long-duration burn-in or GPU stress test is included. Stop resource-heavy applications before optional tests. Temperature readings may be unavailable on some systems.", ForeColor = _muted, AutoSize = true, MaximumSize = new Size(950, 60), Margin = new Padding(14) };
        root.Controls.Add(note);
        _content.Controls.Add(root);
    }

    private void AddTestCard(FlowLayoutPanel root, string title, string description, string button, Action run)
    {
        var card = NewSurface(title, description);
        card.Size = new Size(390, 180);
        card.Controls.Add(MakeButton(button, run, true, 180));
        card.Controls[card.Controls.Count - 1].Location = new Point(16, 112);
        root.Controls.Add(card);
    }

    private async void RunCpuTest()
    {
        if (!ConfirmTest("CPU quick load", "This applies a short CPU workload for up to 6 seconds. Close intensive applications first. Continue?")) return;
        await RunTestAsync("CPU test", () => Diagnostics.QuickCpuTest(6));
    }

    private async void RunRamTest()
    {
        if (!ConfirmTest("RAM pattern check", "This temporarily allocates 32 MB of memory and checks two patterns. Save important work first. Continue?")) return;
        await RunTestAsync("RAM test", () => Diagnostics.MemoryIntegrityTest(32));
    }

    private async void RunStorageTest()
    {
        if (!ConfirmTest("SSD quick check", "This writes and reads a temporary 64 MB test file on the system temp drive, then deletes it. It is not an endurance test. Continue?")) return;
        await RunTestAsync("Storage test", () => Diagnostics.StorageQuickTest(null, 64));
    }

    private static bool ConfirmTest(string name, string message) =>
        MessageBox.Show(message, name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private async Task RunTestAsync(string title, Func<string> test)
    {
        UseWaitCursor = true;
        try
        {
            string result = await Task.Run(test);
            MessageBox.Show(this, result, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { UseWaitCursor = false; }
    }

    private void LaunchWindowsMemoryTest()
    {
        if (!ConfirmTest("Windows Memory Diagnostic", "This opens the Windows memory diagnostic tool. Running the offline test requires a restart. Save your work before scheduling it. Continue?")) return;
        try { Process.Start(new ProcessStartInfo("mdsched.exe") { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not launch diagnostic"); }
    }

    private async void OpenBatteryReport()
    {
        try
        {
            string path = await Task.Run(Diagnostics.BatteryReport);
            if (File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            else MessageBox.Show(this, "Windows could not generate the battery report. Try running Laptop Inspector with administrator access.", "Battery report", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Battery report"); }
    }

    private async void ShowErrorsSecurity()
    {
        SetPage("Errors & security", "Recent Windows warnings/errors and current security configuration");
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = _background };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = _background };
        var status = new Label { Text = "Loading recent Windows events…", ForeColor = _muted, AutoSize = true, Margin = new Padding(12, 14, 0, 0) };
        tools.Controls.Add(MakeButton("Refresh event history", () => LoadEventHistory(status), true, 190)); tools.Controls.Add(status);
        var grid = CreateGrid(); grid.Name = "eventsGrid"; root.Controls.Add(tools, 0, 0); root.Controls.Add(grid, 0, 1); _content.Controls.Add(root);
        AddRows(grid, _rows.Where(x => x.Category == "Security"));
        await LoadEventHistoryAsync(grid, status);
    }

    private async void LoadEventHistory(Label status)
    {
        var grid = FindGridInContent();
        if (grid != null) await LoadEventHistoryAsync(grid, status);
    }

    private DataGridView? FindGridInContent() => _content.Controls.Find("eventsGrid", true).OfType<DataGridView>().FirstOrDefault();

    private async Task LoadEventHistoryAsync(DataGridView grid, Label status)
    {
        status.Text = "Reading System and Application event logs…";
        _events.Clear();
        _events.AddRange(await Task.Run(Diagnostics.GetRecentErrors));
        if (grid.IsDisposed) return;
        AddRows(grid, _rows.Where(x => x.Category == "Security").Concat(_events));
        status.Text = $"Security checks: {_rows.Count(x => x.Category == "Security")} • Events returned: {_events.Count} • Last 30 days";
        _report = CreateReport();
    }

    private void ShowCompare()
    {
        SetPage("Compare laptops", "Compare this laptop with saved Laptop Inspector JSON reports from other devices");
        var panel = NewSurface("Multi-device comparison", "Save an inspection JSON report on each laptop, then select those files here.");
        panel.Dock = DockStyle.Top; panel.Height = 170;
        panel.Controls.Add(MakeButton("Select saved reports…", OpenComparison, true, 210));
        panel.Controls[panel.Controls.Count - 1].Location = new Point(16, 76);
        var explanation = new Label { Text = "The current device is included automatically. Imported reports are read locally and are not uploaded. Up to five reports can be compared at once.", AutoSize = true, ForeColor = _muted, MaximumSize = new Size(850, 45), Location = new Point(16, 125) };
        panel.Controls.Add(explanation);
        _content.Controls.Add(panel);
    }

    private void OpenComparison()
    {
        using var dialog = new OpenFileDialog { Filter = "Laptop Inspector JSON (*.json)|*.json", Multiselect = true, Title = "Select saved laptop reports" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var reports = new List<InspectionReport> { CreateReport() };
        foreach (string file in dialog.FileNames.Take(4))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<InspectionReport>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (loaded != null) reports.Add(loaded);
            }
            catch (Exception ex) { MessageBox.Show(this, $"Could not read {Path.GetFileName(file)}: {ex.Message}", "Invalid report", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
        if (reports.Count < 2) { MessageBox.Show(this, "Select at least one valid saved report in addition to the current laptop."); return; }
        ShowComparisonDialog(reports);
    }

    private void ShowComparisonDialog(List<InspectionReport> reports)
    {
        using var form = new Form { Text = "Laptop comparison", Width = 1250, Height = 720, MinimumSize = new Size(900, 520), StartPosition = FormStartPosition.CenterParent, BackColor = _background };
        var grid = CreateGrid(); grid.Dock = DockStyle.Fill;
        grid.Columns.Clear();
        grid.Columns.Add("Metric", "Metric"); grid.Columns[0].FillWeight = 110;
        foreach (var report in reports)
        {
            string label = string.IsNullOrWhiteSpace(report.MachineLabel) ? report.ComputerName : report.MachineLabel;
            grid.Columns.Add($"Device{grid.Columns.Count}", label.Length > 28 ? label[..28] : label);
        }
        var metrics = new (string Label, string Category, string Item)[]
        {
            ("Inspection score", "", "score"), ("Manufacturer", "Device", "Manufacturer"), ("Model", "Device", "Model"),
            ("Processor", "CPU", "Name"), ("RAM installed", "Memory", "Installed RAM"), ("Graphics", "Graphics", ""),
            ("Storage drives", "Storage", ""), ("Battery health", "Battery", "Estimated health"), ("Battery cycles", "Battery", "Cycle count"),
            ("SSD reliability", "SSD SMART", ""), ("Secure Boot", "Security", "Secure Boot"), ("TPM", "Security", "TPM"),
            ("Defender real-time", "Security", "Real-time protection"), ("Windows", "System", "Windows")
        };
        foreach (var metric in metrics)
        {
            var cells = new List<object?> { metric.Label };
            foreach (var report in reports)
            {
                string value = metric.Item == "score" ? $"{report.Score}/100" : FindReportValue(report, metric.Category, metric.Item);
                if (metric.Item.Length == 0 && metric.Category.Length > 0)
                    value = string.Join("; ", report.Rows.Where(x => x.Category == metric.Category).Select(x => $"{x.Item}: {x.Value}").Take(4));
                cells.Add(value);
            }
            grid.Rows.Add(cells.ToArray());
        }
        form.Controls.Add(grid); form.ShowDialog(this);
    }

    private static string FindReportValue(InspectionReport report, string category, string item)
    {
        var match = report.Rows.FirstOrDefault(x => x.Category.Equals(category, StringComparison.OrdinalIgnoreCase) && x.Item.Equals(item, StringComparison.OrdinalIgnoreCase));
        return match?.Value ?? "Not recorded";
    }

    private void ShowReports()
    {
        SetPage("Reports", "Generate portable inspection reports in PDF, HTML or JSON formats");
        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = _background, WrapContents = true, AutoScroll = true, Padding = new Padding(6) };
        AddTestCard(root, "PDF report", "Portable document with device summary, heuristic score, findings and recent Windows events.", "Export PDF", ExportPdf);
        AddTestCard(root, "HTML report", "Self-contained HTML report that opens in a browser and can be printed.", "Export HTML", ExportHtml);
        AddTestCard(root, "JSON snapshot", "Structured inspection snapshot for later comparison with another laptop.", "Save JSON", ExportJson);
        AddTestCard(root, "Comparison", "Load saved JSON snapshots and compare up to five laptops.", "Compare devices", OpenComparison);
        _content.Controls.Add(root);
    }

    private void ExportJson()
    {
        using var dialog = new SaveFileDialog { Filter = "JSON report|*.json", FileName = $"LaptopInspector-{Environment.MachineName}-{DateTime.Now:yyyyMMdd}.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _report = CreateReport();
        File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(_report, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        MessageBox.Show(this, "JSON snapshot saved. You can import it later in Compare laptops.", "Report saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ExportHtml()
    {
        using var dialog = new SaveFileDialog { Filter = "HTML report|*.html", FileName = $"LaptopInspector-{Environment.MachineName}-{DateTime.Now:yyyyMMdd}.html" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ReportExporter.WriteHtml(CreateReport(), dialog.FileName);
        MessageBox.Show(this, "HTML report saved.", "Report saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ExportPdf()
    {
        using var dialog = new SaveFileDialog { Filter = "PDF report|*.pdf", FileName = $"LaptopInspector-{Environment.MachineName}-{DateTime.Now:yyyyMMdd}.pdf" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ReportExporter.WritePdf(CreateReport(), dialog.FileName);
        MessageBox.Show(this, "PDF report saved.", "Report saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private InspectionReport CreateReport()
    {
        string manufacturer = _rows.FirstOrDefault(x => x.Category == "Device" && x.Item == "Manufacturer")?.Value ?? "";
        string model = _rows.FirstOrDefault(x => x.Category == "Device" && x.Item == "Model")?.Value ?? "";
        var report = new InspectionReport
        {
            ComputerName = Environment.MachineName,
            MachineLabel = string.Join(" ", new[] { manufacturer, model }.Where(x => !string.IsNullOrWhiteSpace(x) && x != "Not available")),
            Score = _score,
            Rows = _rows.ToList(),
            EventHistory = _events.ToList(),
            Checklist = _checklist.Where(x => x.Checked).Select(x => x.Text).ToList()
        };
        if (string.IsNullOrWhiteSpace(report.MachineLabel)) report.MachineLabel = Environment.MachineName;
        return report;
    }

    private static int CalculateScore(List<InfoRow> rows)
    {
        int score = 100;
        string battery = rows.FirstOrDefault(x => x.Category == "Battery" && x.Item == "Estimated health")?.Value ?? "";
        var batteryNumber = System.Text.RegularExpressions.Regex.Match(battery, @"\d+");
        if (batteryNumber.Success && int.TryParse(batteryNumber.Value, out int health))
        {
            if (health < 65) score -= 18;
            else if (health < 80) score -= 9;
        }
        string secureBoot = rows.FirstOrDefault(x => x.Category == "Security" && x.Item == "Secure Boot")?.Value ?? "";
        if (secureBoot.Equals("Disabled / unsupported", StringComparison.OrdinalIgnoreCase)) score -= 3;
        string realtime = rows.FirstOrDefault(x => x.Category == "Security" && x.Item == "Real-time protection")?.Value ?? "";
        if (realtime.Equals("False", StringComparison.OrdinalIgnoreCase)) score -= 12;
        string firewall = rows.FirstOrDefault(x => x.Category == "Security" && x.Item == "Firewall")?.Value ?? "";
        if (firewall.Equals("False", StringComparison.OrdinalIgnoreCase)) score -= 10;
        foreach (var disk in rows.Where(x => x.Category == "SSD SMART" && x.Item.EndsWith("Uncorrected errors", StringComparison.OrdinalIgnoreCase)))
            if (!disk.Value.Contains("Unavailable", StringComparison.OrdinalIgnoreCase) && !disk.Value.StartsWith("0 / 0", StringComparison.OrdinalIgnoreCase)) score -= 15;
        foreach (var disk in rows.Where(x => x.Category == "SSD SMART" && x.Item == "Reliability counters"))
            if (disk.Status == "Bad") score -= 18;
        string memory = rows.FirstOrDefault(x => x.Category == "Memory" && x.Item == "Installed RAM")?.Value ?? "";
        var ramMatch = System.Text.RegularExpressions.Regex.Match(memory, @"\d+(?:\.\d+)?");
        if (ramMatch.Success && double.TryParse(ramMatch.Value, out double ramGb) && ramGb < 8) score -= 8;
        return Math.Clamp(score, 0, 100);
    }

    private void ShowChecklist()
    {
        SetPage("Physical checklist", "Manual inspection points that software cannot reliably verify");
        string[] items =
        {
            "Chassis: dents, cracks, gaps, missing screws, signs of opening", "Hinges: smooth movement, cracks or display wobble",
            "Display: dead/stuck pixels, pressure marks, backlight bleed and scratches", "Keyboard: every key, repeated keys, backlight and function row",
            "Touchpad: click, multi-touch, gestures and palm rejection", "Battery: charging behavior, connector stability and visible deformation",
            "Charger: correct wattage, suitable adapter and cable condition", "USB-A ports: test every port with a known device",
            "USB-C: data, charging and DisplayPort Alt Mode where supported", "HDMI / miniDP: external display output",
            "Audio: speakers, headphone jack and microphone", "Camera: image, focus and privacy shutter",
            "Wi-Fi: connect to a network and test normal use", "Bluetooth: pair a known device",
            "Ethernet / card reader / SIM slot where present", "Fingerprint reader / IR camera / smart card where present",
            "Sleep / wake / lid sensor", "Fan noise and unusual vibration", "Check BIOS password and organization lock status with the seller",
            "Verify serial number against BIOS, chassis and invoice", "Check device de-registration / enterprise enrollment status with seller",
            "Inspect screws, rubber feet, keyboard shine and palmrest wear", "Check for visible liquid damage where safely accessible"
        };
        var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = _background, Padding = new Padding(10) };
        _checklist.Clear();
        foreach (string item in items)
        {
            var check = new CheckBox { Text = item, AutoSize = true, ForeColor = Color.White, Padding = new Padding(5), Width = 1000 };
            _checklist.Add(check); root.Controls.Add(check);
        }
        root.Controls.Add(MakeButton("Export checklist with report", ExportJson, true, 230));
        _content.Controls.Add(root);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _monitorTimer.Stop();
        _monitorTimer.Dispose();
        base.OnFormClosing(e);
    }
}
