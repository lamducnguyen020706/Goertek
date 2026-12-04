using System.Windows.Automation;
using System.Diagnostics;
using Microsoft.Win32;
namespace Gtm;

internal sealed partial class Main
{
    sealed class Form
    {
        readonly Main host; public Window Window { get; }
        public StackPanel Fields { get; } = new(); readonly StackPanel actions = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        public Form(Main host, string title)
        {
            this.host = host; Window = new Window { Owner = host, Title = host.L(title), Width = 590, Height = Math.Min(700, SystemParameters.WorkArea.Height - 40), WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            var panel = new DockPanel { Margin = new(22) }; Window.Content = panel;
            DockPanel.SetDock(actions, Dock.Bottom); panel.Children.Add(actions);
            panel.Children.Add(new ScrollViewer { Content = Fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); Fields.Children.Add(host.Text(title, 24, true));
            Window.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Window.Close(); };
        }
        public void Label(string key) => Fields.Children.Add(host.Text(key, 14, true));
        T Field<T>(string title, T control) where T : Control { var field = new StackPanel { Margin = new(0, 0, 0, 8) }; field.Children.Add(host.Text(title, 14, true)); control.Margin = new(2, 0, 2, 7); AutomationProperties.SetName(control, host.L(title)); field.Children.Add(control); Fields.Children.Add(field); return control; }
        public TextBox Input(string title, string value = "", bool multiline = false) => Field(title, new TextBox { Text = value, Padding = new(7), AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap });
        public PasswordBox Secret(string title) => Field(title, new PasswordBox { Padding = new(7), MaxLength = 64 });
        public ComboBox Choice(string title, IEnumerable<string> items, string val = "")
        {
            var c = Field(title, new ComboBox { ItemsSource = items.ToArray(), MinHeight = 34 });
            var template = new DataTemplate(); var factory = new FrameworkElementFactory(typeof(TextBlock)); factory.SetBinding(TextBlock.TextProperty, new Binding { Converter = new ChoiceLabels(host) }); template.VisualTree = factory; c.ItemTemplate = template; c.SelectedItem = val; if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0; return c;
        }
        public DatePicker Date(string title, DateOnly d) => Field(title, host.DateField(d.ToDateTime(TimeOnly.MinValue)));
        public async Task<bool> ShowSave(Func<Task> save, string ok = "Lưu|保存", Func<Task>? saveDraft = null)
        {
            var done = false; bool saving = false; bool dirty = false;
            Window.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, _) => dirty = true));
            Window.AddHandler(System.Windows.Controls.Primitives.Selector.SelectionChangedEvent, new SelectionChangedEventHandler((_, _) => dirty = true));
            Window.AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent, new RoutedEventHandler((_, _) => dirty = true)); var error = host.Text(""); Fields.Children.Add(error);
            var cancel = host.Btn("Đóng|关闭", () => { Window.Close(); return Task.CompletedTask; }); actions.Children.Add(cancel);
            Button SaveButton(string label, Func<Task> action) => host.Btn(label, async () =>
            {
                if (saving) return;
                saving = true;
                actions.IsEnabled = false;
                try { await action(); done = true; Window.Close(); }
                catch (Exception e) { error.Text = host.Explain(e.Message); error.BringIntoView(); }
                finally { saving = false; actions.IsEnabled = true; }
            });
            if (saveDraft != null) actions.Children.Add(SaveButton("Lưu nháp|Save draft|保存草稿",saveDraft));
            var submit = SaveButton(ok,save);
            Primary(submit);
            actions.Children.Add(submit);
            Window.Closing += (_, e) =>
            {
                if (saving && !done) { e.Cancel = true; return; }
                if (dirty && !done && MessageBox.Show(Window, host.L("Bỏ các thay đổi chưa lưu?|Discard unsaved changes?|放弃未保存的更改？"), "GTM", MessageBoxButton.YesNo) != MessageBoxResult.Yes) e.Cancel = true;
            };
            bool was = host.modal; host.modal = true; try { Window.ShowDialog(); } finally { host.modal = was; }
            await Task.CompletedTask; return done;
        }
    }
    async Task<bool> Authorize()
    {
        if (await Run(() => station.Admin)) return true;
        var has = await Run(() => station.HasPin);
        var f = new Form(this, has ? "Mở khóa quản lý|管理解锁" : "Tạo PIN quản lý|创建管理 PIN");
        var pwd = f.Secret("PIN (6–64 chữ số)|PIN（6–64 位数字）"); var confirm = has ? null : f.Secret("Nhập lại PIN|再次输入 PIN");
        return await f.ShowSave(async () => { var pin = pwd.Password; if (confirm != null && confirm.Password != pin) throw new ArgumentException("pinlength"); await Run(() => { if (has) station.Unlock(pin); else station.Pin(pin); }); });
    }
    async Task Inspect(Slot s)
    {
        s = await Run(() => station.Slot(s.Id)); var revisions = await Run(() => station.Revisions(s.Id));
        var f = new Form(this, JobName(s.Job)); f.Window.Width = Math.Min(800, SystemParameters.WorkArea.Width - 40); f.Label($"{s.Date:dd/MM/yyyy}  ·  {Shift(s.Shift)}  ·  {s.Scheduled:dd/MM/yyyy HH:mm}");
        f.Label(L("Được giao|负责人") + " · " + s.Job.Owner + "    " + (Option("locale", "vi") == "zh" && s.Job.ChineseOutput != "" ? s.Job.ChineseOutput : s.Job.Output));
        if (s.Acknowledged is { } ack) f.Label(L("Đã nhận|已确认") + " · " + (s.AckMethod == "STATION" ? L("Tại trạm|At this station|工作站确认") : s.Ack) + " · " + Calendar.Local(ack).ToString("dd/MM HH:mm"));
        if (s.Deadline is { } d) f.Label(L("Hạn hoàn thành|截止时间") + " · " + d.ToString("dd/MM HH:mm"));
        if (s.Submission != null) f.Label(state!.Waiting.Contains(s.Id) ? "Đã nộp · Chờ đồng bộ Excel|已提交 · 等待 Excel 同步" : "Đã nộp · Đã đồng bộ Excel|已提交 · Excel 已同步");
        foreach (var r in revisions)
        {
            f.Label($"v{r.Revision} · {Calendar.Local(r.Submitted):dd/MM/yyyy HH:mm} · {Outcome(r.Outcome)}");
            f.Label($"{L("Thực hiện|执行")} · {r.Performer}    {L("Nộp|提交")} · {r.Submitter}\n{r.Note}  {r.Reason}");
            foreach (var file in r.Attachments)
            {
                var path = Path.Combine(station.Root, file.Path); var row = Bar(f.Fields);
                row.Children.Add(Btn(file.Name, () => Open(path))); row.Children.Add(Btn("Mở thư mục|打开文件夹", () => Open(Path.GetDirectoryName(path)!)));
            }
        }
        var edits = await Run(() => station.TaskHistory(s.Job.Id));
        if (edits.Count > 0) f.Fields.Children.Add(new Expander { Header = L("Phiên bản công việc|任务版本"), Content = Text(string.Join("\n", edits)) });
        f.Label(L("Người thực hiện|Performed by|执行人") + " · " + s.Job.Owner + " · " + state!.People.FirstOrDefault(p => p.Code == s.Job.Owner)?.Name);
        var employees = state.People.Where(p => p.Active).Select(p => p.Code).ToArray();
        var perform = new ComboBox { ItemsSource = employees, SelectedItem = s.Submission?.Performer ?? s.Job.Owner, Visibility = Visibility.Collapsed, IsEditable = true, IsTextSearchEnabled = true };
        f.Fields.Children.Add(Btn("Người khác thực hiện|Someone else performed this task|由其他人员执行", () => { perform.Visibility = Visibility.Visible; return Task.CompletedTask; }));
        f.Fields.Children.Add(perform);
        var outcome = f.Choice("Kết quả|结果", [Outcome("COMPLETED"), Outcome("NO_DATA")], Outcome(s.Submission?.Outcome ?? "COMPLETED"));
        var note = f.Input("Ghi chú thực hiện|执行备注", s.Submission?.Note ?? "", true);
        var reason = s.Submission == null ? null : f.Input("Lý do sửa|更正原因");
        var files = s.Submission?.Attachments.Select(a => Path.Combine(station.Root, a.Path)).ToList() ?? [];
        var list = new ListBox { Height = 90, AllowDrop = true }; f.Label(s.Job.Files == "YES" ? "Tệp bắt buộc|必需文件" : "Tệp đính kèm|附件"); f.Fields.Children.Add(list);
        void Refresh() { list.ItemsSource = files.Select(path => File.Exists(path) ? $"{Path.GetFileName(path)}   ·   {new FileInfo(path).Length:N0} B" : L("Thiếu tệp|文件缺失") + " · " + path).ToArray(); }
        void Add(IEnumerable<string> paths) { foreach (var p in paths) if (!files.Contains(p)) files.Add(p); Refresh(); }
        Refresh();
        list.Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) Add(paths); };
        var controls = Bar(f.Fields); controls.Children.Add(Btn("Thêm tệp…|添加文件…", () => { var pick = new OpenFileDialog { Multiselect = true }; if (pick.ShowDialog(f.Window) == true) Add(pick.FileNames); return Task.CompletedTask; }));
        controls.Children.Add(Btn("Bỏ tệp đã chọn|移除选中文件", () => { if (list.SelectedIndex >= 0) files.RemoveAt(list.SelectedIndex); Refresh(); return Task.CompletedTask; }));
        if (s.Attention(station.Now)) controls.Children.Add(Btn("Xác nhận báo động|确认警报", async () => { await Run(() => station.Acknowledge(s.Id)); await Poll(true); }));
        f.Label($"{L("Nộp cho ngày|提交工作日")} {s.Date:dd/MM/yyyy} · {Shift(s.Shift)}");
        string attempt = Guid.NewGuid().ToString("N");
        var saved = await f.ShowSave(async () =>
        {
            if (s.Submission != null && !await Authorize()) throw new ArgumentException("pin");
            string a = perform.Text, b = perform.Text, c = outcome.SelectedIndex == 1 ? "NO_DATA" : "COMPLETED", n = note.Text, why = reason?.Text ?? ""; var paths = files.ToArray();
            await Run(() => { station.Submit(s.Id, attempt, c, b, a, n, paths, why); station.Sync(); });
        }, s.Submission == null ? "Nộp công việc|提交任务" : "Lưu bản sửa|保存修订"); if (saved) await Poll(true);
    }
    string Outcome(string code) => code == "NO_DATA" ? L("Không phát sinh|无发生") : L("Đã thực hiện|已完成");
    Task Open(string path) { if (!File.Exists(path) && !Directory.Exists(path)) throw new FileNotFoundException(L("Thiếu tệp|文件缺失"), path); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); return Task.CompletedTask; }
    async Task Editor(Job? j, bool duplicate = false, bool activate = false)
    {
        if (!await Authorize()) return;
        var f = new Form(this, j == null ? "Thêm công việc|新建任务" : "Sửa công việc|编辑任务");
        bool isNew = j == null; var original = duplicate ? null : j;
        if (duplicate && j != null) j = j with { Id = "TSK-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), Active = "NO" };
        j ??= new Job("TSK-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), ""); f.Label(j.Id);
        var name = f.Input("Tên công việc|任务名称", j.Name); var cn = f.Input("Tên tiếng Trung|中文名称", j.Chinese);
        var en = f.Input("Tên tiếng Anh|English name|英文名称", j.English); var enDesc = f.Input("Mô tả tiếng Anh|English description|英文描述", j.EnglishDescription); var enOutput = f.Input("Kết quả tiếng Anh|English output|英文输出", j.EnglishOutput);
        var desc = f.Input("Mô tả|描述", j.Description); var zhDesc = f.Input("Mô tả tiếng Trung|中文描述", j.ChineseDescription);
        var department = f.Input("Bộ phận|部门", j.Department); var owner = f.Choice("Người phụ trách|负责人", state!.People.Where(p => p.Active).Select(p => p.Code).Append(j.Owner).Prepend("").Distinct(), j.Owner);
        var ownerSearch=new TextBox{Margin=new(2),Padding=new(7),ToolTip=L("Tìm mã hoặc tên nhân viên|Search employee code or name|搜索员工编号或姓名")};
        var ownerField=(StackPanel)owner.Parent;ownerField.Children.Insert(1,ownerSearch);
        ownerSearch.TextChanged+=(_,_)=>{
            var chosen=owner.SelectedItem;
            owner.ItemsSource=state!.People.Where(p=>p.Active&&(p.Code+" "+p.Name).Contains(ownerSearch.Text,StringComparison.OrdinalIgnoreCase)).Select(p=>p.Code).Prepend("").ToArray();
            if(owner.Items.Contains(chosen))owner.SelectedItem=chosen;
        };
        var output = f.Input("Kết quả cần có|预期输出", j.Output); var zout = f.Input("Kết quả tiếng Trung|中文预期输出", j.ChineseOutput);
        var cycle = f.Choice("Chu kỳ|周期", ["D", "W", "M", "Q", "ONCE"], j.Cycle);
        var days = Bar(f.Fields); var checks = new List<CheckBox>();
        for (int i = 0; i < 7; i++) { var c = new CheckBox { Content = L(new[] { "T2|周一", "T3|周二", "T4|周三", "T5|周四", "T6|周五", "T7|周六", "CN|周日" }[i]), Margin = new(5), IsChecked = j.Rule == "" ? i < 6 : j.Rule.Split(',').Contains(Calendar.Weekdays[i]) }; checks.Add(c); days.Children.Add(c); }
        var md = f.Input("Ngày trong tháng (1,10,20)|月中日期（1,10,20）", j.Rule.Contains("DAY=") ? j.Rule.Split("DAY=")[^1] : "1");
        var monthDays = new WrapPanel(); var selectedDays = md.Text.Split(',').Select(x => int.TryParse(x, out int n) ? n : 0).ToHashSet();
        for (int d = 1; d <= 31; d++)
        {
            int number = d; var chip = new System.Windows.Controls.Primitives.ToggleButton { Content = d.ToString(), IsChecked = selectedDays.Contains(d), Width = 39, Height = 33, Margin = new(2) };
            chip.Click += (_, _) => { if (chip.IsChecked == true) { if(cycle.Text=="Q") { selectedDays.Clear(); foreach(var sibling in monthDays.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>()) if(sibling!=chip) sibling.IsChecked=false; } selectedDays.Add(number); } else selectedDays.Remove(number); md.Text = string.Join(",", selectedDays.Where(n => n > 0).Order()); };
            monthDays.Children.Add(chip);
        }
        f.Fields.Children.Add(monthDays);
        var last = new CheckBox { Content = L("Ngày cuối tháng|月末"), IsChecked = j.Rule == "LAST_DAY" }; f.Fields.Children.Add(last);
        var qm = f.Choice("Tháng trong quý|季度内月份", ["1", "2", "3"], j.Rule.StartsWith("MONTH=") ? j.Rule.Substring(6, 1) : "1");
        var once = f.Date("Ngày thực hiện một lần|单次日期", j.Rule.StartsWith("DATE=") && DateOnly.TryParse(j.Rule[5..], out var one) ? one : anchor);
        var sh = f.Choice("Ca áp dụng|适用班次", ["", "DAY", "NIGHT", "DAY,NIGHT"], j.Shifts);
        var time = f.Input("Giờ thông báo (HH:mm)|通知时间（HH:mm）", j.Time); var due = f.Input("Hạn hoàn thành (HH:mm)|截止时间（HH:mm）", j.Due); var offset = f.Choice("Hạn cách ngày làm việc|截止日期偏移", ["", "0", "1"], j.Offset);
        var req = f.Choice("Bắt buộc tệp|文件必需", ["", "YES", "NO"], j.Files); var ext = f.Input("Định dạng tệp|扩展名", j.Extensions);
        var reminder = f.Input("Nhắc lại sau (phút)|提醒间隔（分钟）", j.Reminder); var priority = f.Choice("Mức ưu tiên|优先级", ["", "HIGH", "NORMAL", "LOW"], j.Priority); var remark = f.Input("Ghi chú|备注", j.Note);
        if (isNew) req.SelectedItem = "NO";
        Job Draft(bool enabled = true)
        {
            var rule = cycle.Text switch { "M" => last.IsChecked == true ? "LAST_DAY" : "DAY=" + md.Text, "Q" => "MONTH=" + qm.Text + ";DAY=" + md.Text, "ONCE" => "DATE=" + once.SelectedDate?.ToString("yyyy-MM-dd"), _ => string.Join(",", checks.Select((c, i) => c.IsChecked == true ? Calendar.Weekdays[i] : null).Where(a => a != null)) };
            return j with { Name = name.Text.Trim(), English = en.Text, EnglishDescription = enDesc.Text, EnglishOutput = enOutput.Text, Description = desc.Text, Chinese = cn.Text, ChineseDescription = zhDesc.Text, Department = department.Text, Owner = owner.Text, Cycle = cycle.Text, Rule = rule, Time = time.Text, Due = due.Text, Output = output.Text, ChineseOutput = zout.Text, Files = req.Text, Extensions = ext.Text.ToUpperInvariant(), Shifts = sh.Text, Active = enabled ? "YES" : "NO", Priority = priority.Text, Note = remark.Text, Reminder = reminder.Text, Offset = offset.Text };
        }
        var preview = Text(""); void UpdatePreview()
        {
            try
            {
                var job = Draft(); var lines = new List<string>(); var today = DateOnly.FromDateTime(station.LocalNow);
                for (int i = 0; i < 370 && lines.Count < 3; i++)
                {
                    var date = today.AddDays(i); var plan = state.Plans.LastOrDefault(p => p.Effective <= date) ?? throw new ArgumentException("plan");
                    if (!Calendar.Matches(job.Cycle, job.Rule, date)) continue;
                    foreach (var shift in job.Shifts.Split(',')) { var scheduled = plan.Resolve(date, shift, Calendar.Clock(job.Time)); if (scheduled < station.LocalNow) continue; lines.Add($"{date:dd/MM} · {Shift(shift)} · {scheduled:dd/MM HH:mm}   {job.Deadline(date, scheduled):dd/MM HH:mm}"); }
                }
                preview.Text = string.Join("\n", lines) + "\n" + L("Ngày không tồn tại được bỏ qua.|不存在的日期将跳过。");
            }
            catch (Exception e) { preview.Text = Explain(e.Message); }
        }
        f.Fields.Children.Add(preview);
        void VisibilityFor(FrameworkElement element, bool show)
        {
            ((FrameworkElement)element.Parent).Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        }
        void RecurrenceChanged()
        {
            days.Visibility = cycle.SelectedIndex < 2 ? Visibility.Visible : Visibility.Collapsed;
            VisibilityFor(md, false); monthDays.Visibility = cycle.Text is "M" or "Q" ? Visibility.Visible : Visibility.Collapsed; last.Visibility = cycle.Text == "M" ? Visibility.Visible : Visibility.Collapsed;
            VisibilityFor(qm, cycle.Text == "Q"); VisibilityFor(once, cycle.Text == "ONCE");
            UpdatePreview();
        }
        var advanced = new StackPanel();
        foreach (var control in new FrameworkElement[] { en, enDesc, enOutput, cn, desc, zhDesc, department, output, zout, due, offset, reminder, priority, remark })
        {
            var field = (UIElement)control.Parent; f.Fields.Children.Remove(field); advanced.Children.Add(field);
        }
        f.Fields.Children.Insert(f.Fields.Children.Count - 1, new Expander { Header = L("Thông tin bổ sung và bản dịch|Details and translations|详细信息与翻译"), Content = advanced, Margin = new(0, 12, 0, 8) });
        f.Window.Width = Math.Min(960, SystemParameters.WorkArea.Width - 40);
        var layout = new Grid(); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        var parent = (ScrollViewer)((DockPanel)f.Window.Content).Children[1]; parent.Content = null; parent.Content = layout; layout.Children.Add(f.Fields);
        f.Fields.Children.Remove(preview); var previewPane=new StackPanel(); previewPane.Children.Add(Text("Lịch chạy dự kiến|Upcoming schedule|预计排程",18,true)); previewPane.Children.Add(preview); var previewCard = Card(previewPane); Grid.SetColumn(previewCard, 1); previewCard.VerticalAlignment = VerticalAlignment.Top; previewCard.Margin = new(20, 0, 0, 0); layout.Children.Add(previewCard);
        f.Fields.Children.Insert(4, Btn("+ Nhân viên|+ Employee|+ 员工", async () => { await Employees(); owner.ItemsSource = state!.People.Where(p => p.Active).Select(p => p.Code).Prepend("").ToArray(); }));
        if (state!.Plans.Count == 0) f.Fields.Children.Insert(4, Btn("Thiết lập ca|Set up shifts|设置班次", async () => { await PlanEditor(); UpdatePreview(); }));
        f.Window.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, _) => UpdatePreview()));
        f.Window.AddHandler(System.Windows.Controls.Primitives.Selector.SelectionChangedEvent, new SelectionChangedEventHandler((_, _) => RecurrenceChanged()));
        foreach (var c in checks) c.Click += (_, _) => UpdatePreview(); last.Click += (_, _) => UpdatePreview();
        RecurrenceChanged();
        bool editingActiveTask = original?.Active == "YES";
        async Task SaveDefinition(bool active)
        {
            if (!await Authorize()) throw new ArgumentException("pin");
            var job = Draft(active);
            await Run(() => { station.Propose(job, original); station.Sync(); });
        }
        string action = editingActiveTask && !activate ? "Lưu thay đổi|Save changes|保存更改" : "Lưu và kích hoạt|Save and activate|保存并启用";
        Func<Task>? draft = original?.Active=="YES" ? null : () => SaveDefinition(false);
        if (await f.ShowSave(() => SaveDefinition(true), action, draft)) await Poll(true);
    }
}
