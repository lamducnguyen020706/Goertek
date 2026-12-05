using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Media;
using Forms = System.Windows.Forms;
namespace Gtm;

internal sealed record Snapshot(List<Job> Jobs, List<Slot> Slots, List<Employee> People, List<Plan> Plans, int Pending, string Error, string Workbook, Dictionary<string, string> Options, HashSet<string> Waiting, HashSet<string> PendingTasks);
internal sealed partial class Main : Window
{
    readonly Station station;
    readonly SemaphoreSlim gate = new(1);
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Forms.NotifyIcon tray = new() { Icon = System.Drawing.SystemIcons.Application, Text = "GTM · Goertek Task Management", Visible = true };
    readonly SimulatedBeacon beacon = new();
    readonly SoundPlayer sound = new(Path.Combine(AppContext.BaseDirectory, "resources", "alert.wav"));
    readonly StackPanel nav = new() { Width = 215, Margin = new(14) }, body = new();
    readonly TextBlock clock = new(), status = new(), attention = new(), countdown = new();
    readonly DockPanel shell = new(), side = new();
    readonly Grid content = new();
    Snapshot? state; DateTimeOffset lastInput = DateTimeOffset.UtcNow; int page; bool closing, refreshing, fullscreen, modal; string visualSignature = "";
    string filter = "", scope = "week", shift = "", metric = "", employeeFilter = "";
    DateOnly anchor; Slot? next; DateTimeOffset lastPoll;
    (DateOnly, string)? lastShift;
    readonly string[] titles = ["Trực đầu chuyền|Station watch|产线值守", "Tổng quan|Overview|总览", "Tiến độ công việc|Task schedule|任务进度", "Quản lý công việc|Task management|任务管理", "Lịch sử thực hiện|Execution history|执行记录", "Cài đặt|Settings|设置"];
    Gtm.Workspace.WorkspaceHost? workspace;
    bool ringing;
    public async Task StartWorkspace()
    {
        // The station window starts hidden, so WPF has not attached its visual tree.
        var handle = new WindowInteropHelper(this).EnsureHandle();
        var source = HwndSource.FromHwnd(handle) ?? throw new InvalidOperationException("Không tìm thấy cửa sổ quản trị GTM.");
        source.AddHook(OnWindowMessage);

        var host = new Gtm.Workspace.WorkspaceHost(station, gate, active =>
        {
            if (ringing == active) return;
            if (active) sound.PlayLooping(); else sound.Stop();
            ringing = active;
        }, () => Dispatcher.BeginInvoke(new Action(() => { ShowWindow(); _ = Go(1); })),
        () => Dispatcher.BeginInvoke(new Action(async () => await Exit(false))), ApplyWindowsOption);
        await Task.Run(host.Start);
        workspace = host;
        SetThreadExecutionState(await Run(() => station.Get("awake") == "ON") ? 0x80000001u : 0x80000000u);
    }

    void ApplyWindowsOption(string key, bool enabled)
    {
        if (key == "awake")
        {
            Dispatcher.Invoke(() => SetThreadExecutionState(enabled ? 0x80000001u : 0x80000000u));
            return;
        }
        using var run = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled) run.SetValue("GTM", "\"" + Environment.ProcessPath + "\"");
        else run.DeleteValue("GTM", false);
    }

    public void OpenWorkspace() => workspace?.Open();

    IntPtr OnWindowMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == App.Wake) OpenWorkspace();
        return IntPtr.Zero;
    }

    public Main(Station s)
    {
        station = s; Title = "GTM · Goertek Task Management"; Width = 1280; Height = 800; MinWidth = 760; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Content = shell; SetResourceReference(BackgroundProperty, "Canvas"); SetResourceReference(ForegroundProperty, "Ink"); UseLayoutRounding = true; SnapsToDevicePixels = true;
        anchor = DateOnly.FromDateTime(s.LocalNow);
        side.SetResourceReference(BackgroundProperty, "Side"); side.Children.Add(nav); DockPanel.SetDock(side, Dock.Left); shell.Children.Add(side);
        var right = new DockPanel { Margin = new(22, 14, 22, 16) }; shell.Children.Add(right);
        var footer = new StackPanel(); footer.Children.Add(attention); footer.Children.Add(status); DockPanel.SetDock(footer, Dock.Bottom); right.Children.Add(footer); right.Children.Add(content);
        content.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body });
        tray.DoubleClick += (_, _) => workspace?.Open();
        tray.ContextMenuStrip = new Forms.ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("GTM", null, (_, _) => workspace?.Open());
        tray.ContextMenuStrip.Items.Add("Công cụ quản trị · Station tools", null, (_, _) => workspace?.Open(settings: true));
        tray.ContextMenuStrip.Items.Add("Thoát · Exit", null, async (_, _) => await Exit());
        Closing += (_, e) => { if (!closing) { e.Cancel = true; Hide(); tray.ShowBalloonTip(2000, "GTM", L("GTM tiếp tục theo dõi trong khay hệ thống.|GTM 将继续在系统托盘中监控。"), Forms.ToolTipIcon.Info); } };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.F11) { Full(); e.Handled = true; } if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { search?.Focus(); search?.SelectAll(); e.Handled = true; } };
        InputManager.Current.PreProcessInput += InputSeen;
        Closed += (_, _) => InputManager.Current.PreProcessInput -= InputSeen;
        Loaded += async (_, _) => { await Poll(); timer.Start(); };
        timer.Tick += async (_, _) =>
        {
            if (!IsVisible) return;
            var now = station.Now; var local = Calendar.Local(now);
            if (!modal && page != 0 && int.TryParse(Option("idle", "0"), out int minutes) && minutes > 0 && now - lastInput >= TimeSpan.FromMinutes(minutes)) { page = 0; Render(); }
            clock.Text = local.ToString("HH:mm:ss"); countdown.Text = next == null ? "" : Countdown(next.Scheduled - local);
            var demands = state?.Slots.Count(s => s.Attention(now)) ?? 0;
            attention.Text = demands == 0 ? "" : L("Đến giờ nộp|Due for submission|待提交") + "   " + demands;
            if ((now - lastPoll).TotalSeconds >= 5 && !refreshing) await Poll();
        };
    }
    void InputSeen(object sender, PreProcessInputEventArgs e)
    {
        if (e.StagingItem.Input is KeyEventArgs or MouseButtonEventArgs or MouseWheelEventArgs) lastInput = station.Now;
    }
    string Countdown(TimeSpan t) => t <= TimeSpan.Zero ? L("Đến giờ|已到时间") : $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    void ShowWindow() { Show(); WindowState = WindowState.Normal; Activate(); }
    void Full() { fullscreen = !fullscreen; WindowStyle = fullscreen ? WindowStyle.None : WindowStyle.SingleBorderWindow; WindowState = fullscreen ? WindowState.Maximized : WindowState.Normal; side.Visibility = fullscreen ? Visibility.Collapsed : Visibility.Visible; }
    string L(string s) => Words.Get(s, Option("locale", "vi"));
    string Option(string k, string fallback) => state?.Options.GetValueOrDefault(k) is { Length: > 0 } v ? v : fallback;
    string JobName(Job j) => Option("locale", "vi") == "en" && j.English != "" ? j.English : Option("locale", "vi") == "zh" && j.Chinese != "" ? j.Chinese : j.Name;
    string Shift(string s) => s == "DAY" ? L("Ca ngày|白班") : L("Ca đêm|夜班");
    async Task<T> Run<T>(Func<T> f) { await gate.WaitAsync(); try { return await Task.Run(f); } finally { gate.Release(); } }
    async Task Run(Action f) => await Run(() => { f(); return true; });
    async Task Poll(bool force = false)
    {
        if (refreshing && !force) return; refreshing = true; lastPoll = station.Now;
        try
        {
            if (force && workspace != null) await workspace.Invalidate();
            var snap = await Run(() =>
            {
                var path = station.WorkbookPath;
                var slots = station.Slots(DateOnly.MinValue, DateOnly.MaxValue);
                return new Snapshot(station.Jobs(), slots, station.Employees(), station.Plans(), station.Pending, station.SyncMessage, path,
                    new[] { "locale", "theme", "audio", "usb", "reminder", "size", "density", "awake", "startup", "idle", "retention" }.ToDictionary(k => k, k => station.Get(k)), station.QueuedSlots(),station.PendingEdits().ToHashSet());
            });
            var old = state; state = snap; var current = Current();

            if (old == null && current is { } initial) { anchor = initial.Item1; }
            lastShift = current;
            beacon.Connect(Option("usb", "") == "SIM");
            SetThreadExecutionState(Option("awake", "OFF") == "ON" ? 0x80000001u : 0x80000000u);
            status.Text = $"Excel · {(snap.Error != "" ? L("Lỗi / chờ thử lại|错误 / 待重试") : snap.Pending > 0 ? L("Chờ đồng bộ|等待同步") : L("Đã đồng bộ|已同步"))}   {snap.Pending}       LTD-1101J · {(beacon.Connected ? L("Mô phỏng|模拟") : L("Chưa kết nối|未连接"))}"; status.ToolTip = snap.Error;
            var signature = string.Join(",", snap.Slots.Select(s => $"{s.Id}{Mark(s)}{s.Submission?.Revision}{s.Job.Name}{s.Job.Owner}")) + "|" + current + "|" + snap.Pending + "|" + snap.Error;
            if (!modal && (force || old == null || page == 0 && visualSignature != signature)) { visualSignature = signature; Render(); }
        }
        catch (Exception e) { status.Text = L("Lỗi dữ liệu|数据错误") + " · " + e.Message; }
        finally { refreshing = false; }
    }

    (DateOnly, string)? Current()
    {
        var now = station.LocalNow; var today = DateOnly.FromDateTime(now);
        foreach (var date in new[] { today, today.AddDays(-1) })
        {
            var p = state?.Plans.LastOrDefault(x => x.Effective <= date); if (p == null) continue;
            foreach (var code in new[] { "DAY", "NIGHT" }) { var (a, b) = ShiftCalendar.Window(state!.Plans, date, code); if (now >= a && now < b) return (date, code); }
        }
        return null;
    }
    Button Btn(string text, Func<Task> click)
    {
        var b = new Button { Content = L(text) }; b.Click += async (_, _) => { b.IsEnabled = false; try { await click(); } catch (Exception e) { Error(e); } finally { b.IsEnabled = true; } }; return b;
    }
    static void Primary(Button button)
    {
        button.SetResourceReference(BackgroundProperty, "Accent");
        button.SetResourceReference(ForegroundProperty, "AccentInk");
    }
    string LocaleName => Option("locale", "vi") switch { "en" => "en-GB", "zh" => "zh-CN", _ => "vi-VN" };
    DatePicker DateField(DateTime? date) => new()
    {
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(LocaleName),
        SelectedDate = date,
        Margin = new(3)
    };
    void Error(Exception e) => MessageBox.Show(this, Explain(e.Message), "GTM", MessageBoxButton.OK, MessageBoxImage.Warning);
    string Explain(string k) => k switch
    {
        "pin" or "pinlength" => L("Kiểm tra PIN quản lý (6–64 chữ số).|请检查管理 PIN（6–64 位数字）。"),
        "wait" => L("Đã nhập sai PIN. Vui lòng đợi rồi thử lại.|PIN 错误，请稍后重试。"),
        "name" => L("Nhập tên công việc.|Enter a task name.|请输入任务名称。"),
        "plan" => L("Thiết lập ca làm việc trước khi kích hoạt.|Set up a shift plan before activating.|请先设置班次。"),
        "employee" => L("Hãy chọn mã nhân viên đang hoạt động.|请选择有效的员工编号。"),
        "files" or "extension" or "empty" => L("Kiểm tra tệp bắt buộc, dung lượng và đuôi tệp.|请检查必需文件、文件大小及扩展名。"),
        "shift" or "time" or "effective" or "deadline" => L("Kiểm tra ca, ngày hiệu lực, giờ thông báo và hạn hoàn thành.|请检查班次、生效日期、通知和截止时间。"),
        "note" or "reason" => L("Hãy nhập ghi chú giải thích.|请填写说明。"),
        "rule" => L("Quy tắc lịch chưa hợp lệ.|排程规则无效。"),
        "conflict" => L("Dữ liệu đã thay đổi. Kiểm tra Excel và tải lại.|数据已变更。请检查 Excel 并重新加载。"),
        "future" => L("Chưa đến giờ thực hiện.|尚未到执行时间。"),
        _ => k
    };
    TextBlock Text(string value, double size = 15, bool bold = false) => new() { Text = L(value), TextWrapping = TextWrapping.Wrap, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new(2, 4, 2, 4) };
    Border Card(UIElement child) { var b = new Border { Child = child, CornerRadius = new(10), Padding = new(18), Margin = new(0, 5, 0, 9) }; b.SetResourceReference(Border.BackgroundProperty, "Panel"); return b; }
    WrapPanel Bar(Panel parent) { var p = new WrapPanel(); parent.Children.Add(p); return p; }
    Task Go(int i)
    {
        page = i; filter = ""; metric = ""; ((ScrollViewer)content.Children[0]).ScrollToTop(); Render();
        if (SystemParameters.ClientAreaAnimation) body.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0.78, 1, TimeSpan.FromMilliseconds(120)));
        return Task.CompletedTask;
    }
    void Render()
    {
        if (state == null) return; ((ScrollViewer)content.Children[0]).VerticalScrollBarVisibility = page == 2 ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto; Theme(); nav.Children.Clear(); body.Children.Clear(); search = null;
        nav.Children.Add(Text("GTM", 34, true)); nav.Children.Add(Text("Goertek Task Management", 13)); if (station.IsDemo) { nav.Children.Add(Text("DEMO", 16, true)); nav.Children.Add(Btn("Thử nghiệm|Scenarios|演示场景", DemoMenu)); }
        nav.Children.Add(new Border { Height = 25 });
        for (int i = 0; i < 6; i++) { int idx = i; var b = Btn(titles[i], () => Go(idx)); b.HorizontalContentAlignment = HorizontalAlignment.Left; b.FontWeight = idx == page ? FontWeights.Bold : FontWeights.Normal; if (idx == page) { Primary(b); } nav.Children.Add(b); }
        nav.Children.Add(Btn("Toàn màn hình · F11|全屏 · F11", () => { Full(); return Task.CompletedTask; }));
        nav.Children.Add(Btn("Thoát GTM|退出 GTM", Exit));
        body.Children.Add(Text(titles[page], 28, true)); if (page == 0) Watch(); if (page == 1) Overview(); if (page == 2) Dashboard(); if (page == 3) TasksPage(); if (page == 4) History(); if (page == 5) Settings();
    }
    Task Exit() => Exit(true);
    async Task Exit(bool confirm)
    {
        if (confirm && MessageBox.Show(this, L("Dừng theo dõi và thoát GTM?|停止监控并退出 GTM？"), "GTM", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        timer.Stop(); closing = true; if (workspace != null) await workspace.DisposeAsync(); await gate.WaitAsync(); beacon.Connect(false); tray.Dispose(); sound.Stop(); sound.Dispose(); station.Dispose(); Application.Current.Shutdown();
    }
    string appliedTheme = "";
    void Theme()
    {
        var theme = Option("theme", "Dark");
        bool dark = theme == "Dark" || theme == "Windows" && (int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0;
        string selectedTheme = dark ? "Dark" : "Light";
        if (appliedTheme != selectedTheme)
        {
            var palette = new ResourceDictionary { Source = new Uri("/GTM;component/Themes/" + selectedTheme + ".xaml", UriKind.Relative) };
            foreach (var key in palette.Keys) Application.Current.Resources[key] = palette[key];
            appliedTheme = selectedTheme;
        }
        FontSize = Option("size", "") == "large" ? 18 : 15; Application.Current.Resources["BodySize"] = FontSize;
    }
    void Watch()
    {
        var now = station.LocalNow; var current = Current(); var slots = state!.Slots; var header = new StackPanel();
        header.Children.Add(Text(now.ToString("dddd, dd/MM/yyyy", CultureInfo.GetCultureInfo(Option("locale", "vi") == "en" ? "en-US" : Option("locale", "vi") == "vi" ? "vi-VN" : "zh-CN")), 18));
        clock.Text = now.ToString("HH:mm:ss"); clock.FontSize = fullscreen ? 78 : 52; clock.FontWeight = FontWeights.Light; Detach(clock); header.Children.Add(clock);
        if (current is { } c) { var p = state.Plans.Last(x => x.Effective <= c.Item1); var (a, b) = ShiftCalendar.Window(state.Plans, c.Item1, c.Item2); header.Children.Add(Text($"{Shift(c.Item2)}   ·   {c.Item1:dd/MM/yyyy}    {a:HH:mm}–{b:HH:mm}")); }
        var watchGrid = new Grid { Margin = new(0, 10, 0, 8) };
        watchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star) });
        watchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7, GridUnitType.Star) });
        var clockCard = Card(header); clockCard.Margin = new(0, 0, 16, 0); watchGrid.Children.Add(clockCard);
        body.Children.Add(watchGrid);
        next = slots.Where(s => s.Scheduled > now && s.Submission == null).MinBy(s => s.Scheduled);
        var primary = new StackPanel(); primary.Children.Add(Text("Công việc tiếp theo|下一项任务", 14));
        if (next is { } n)
        {
            primary.Children.Add(Text(JobName(n.Job), 26, true)); primary.Children.Add(Text($"{n.Job.Owner}   ·   {n.Scheduled:dd/MM HH:mm}")); Detach(countdown); countdown.FontSize = 28; countdown.Text = Countdown(n.Scheduled - now); primary.Children.Add(countdown);
        }
        else if (!slots.Any(s => s.Submission == null)) { primary.Children.Add(Text(slots.Count == 0 ? "Chưa có lịch đang hoạt động|尚无有效排程" : "Đã hoàn thành công việc trong lịch|计划任务已全部完成", 22, true)); primary.Children.Add(Btn("Quản lý công việc|管理任务", () => Go(3))); }
        var nextCard = Card(primary); Grid.SetColumn(nextCard, 1); watchGrid.Children.Add(nextCard);
        watchGrid.SizeChanged += (_, _) =>
        {
            bool narrow = watchGrid.ActualWidth < 680;
            if (narrow && watchGrid.RowDefinitions.Count == 0) { watchGrid.RowDefinitions.Add(new RowDefinition()); watchGrid.RowDefinitions.Add(new RowDefinition()); }
            Grid.SetColumn(nextCard, narrow ? 0 : 1); Grid.SetRow(nextCard, narrow ? 1 : 0);
            Grid.SetColumnSpan(clockCard, narrow ? 2 : 1); Grid.SetColumnSpan(nextCard, narrow ? 2 : 1);
        };
        var shiftWork = slots.Where(s => s.Date == current?.Item1 && s.Shift == current?.Item2).ToList();
        body.Children.Add(Text($"{L("Ca hiện tại|Current shift|当前班次")} · {shiftWork.Count(s => s.Submission != null)}/{shiftWork.Count} {L("đã nộp|submitted|已提交")}", 15, true));
        foreach (var group in new[] { (L("Đến giờ nộp|Due for submission|待提交"), slots.Where(s => s.Attention(station.Now))), (L("Lịch còn lại trong ca|本班剩余任务"), slots.Where(s => s.Scheduled > now && s.Date == current?.Item1 && s.Shift == current?.Item2)) })
        {
            var list = group.Item2.OrderBy(s => s.Scheduled).ToList(); if (list.Count == 0) continue;
            body.Children.Add(Text(group.Item1 + "   " + list.Count, 18, true));
            foreach (var s in list)
            {
                var bar = Bar(body); bar.Children.Add(Btn($"{s.Scheduled:dd/MM HH:mm}   {JobName(s.Job)}   ·   {s.Job.Owner}", () => Inspect(s)));

            }
        }
    }
    static void Detach(FrameworkElement el) { if (el.Parent is Panel p) p.Children.Remove(el); }
    TextBox? search;
}
