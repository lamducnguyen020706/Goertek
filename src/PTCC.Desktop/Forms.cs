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
        T Field<T>(string title, T control) where T : Control { Label(title); control.Margin = new(2, 0, 2, 7); AutomationProperties.SetName(control, host.L(title)); Fields.Children.Add(control); return control; }
        public TextBox Input(string title, string value = "", bool multiline = false) => Field(title, new TextBox { Text = value, Padding = new(7), AcceptsReturn = multiline, TextWrapping = TextWrapping.Wrap });
        public PasswordBox Secret(string title) => Field(title, new PasswordBox { Padding = new(7), MaxLength = 64 });
        public ComboBox Choice(string title, IEnumerable<string> items, string val = "")
        {
            var c = Field(title, new ComboBox { ItemsSource = items.ToArray(), MinHeight = 32 }); c.SelectedItem = val; if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0; return c;
        }
        public DatePicker Date(string title, DateOnly d) => Field(title, new DatePicker { SelectedDate = d.ToDateTime(TimeOnly.MinValue) });
        public async Task<bool> ShowSave(Func<Task> save, string ok = "Lưu|保存")
        {
            var done = false; bool saving = false; var error = host.Text(""); Fields.Children.Add(error);
            var cancel = host.Btn("Đóng|关闭", () => { Window.Close(); return Task.CompletedTask; }); actions.Children.Add(cancel);
            var submit = host.Btn(ok, async () =>
            {
                if (saving) return; saving = true; cancel.IsEnabled = false;
                try { await save(); done = true; Window.Close(); }
                catch (Exception e) { error.Text = host.Explain(e.Message); error.BringIntoView(); }
                finally { saving = false; cancel.IsEnabled = true; }
            }); actions.Children.Add(submit);
            Window.Closing += (_, e) => { if (saving && !done) e.Cancel = true; };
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
        var f = new Form(this, JobName(s.Job)); f.Label($"{s.Date:dd/MM/yyyy}  ·  {Shift(s.Shift)}  ·  {s.Scheduled:dd/MM/yyyy HH:mm}");
        f.Label(L("Được giao|负责人") + " · " + s.Job.Owner + "    " + (Option("locale","vi")=="zh" && s.Job.ChineseOutput!=""?s.Job.ChineseOutput:s.Job.Output));
        if (s.Acknowledged is { } ack) f.Label(L("Đã nhận|已确认") + " · " + s.Ack + " · " + Calendar.Local(ack).ToString("dd/MM HH:mm"));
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
        var employees = state!.People.Where(p => p.Active).Select(p => p.Code).Prepend("").ToArray();
        var submit = f.Choice("Người nộp|提交人", employees, who); var perform = f.Choice("Người thực hiện|执行人", employees, who);
        var formShift=Current();string? previousSubmit=who;
        submit.SelectionChanged += (_, _) => {
            if (string.IsNullOrEmpty(perform.SelectedItem as string) || perform.SelectedItem as string == previousSubmit)perform.SelectedItem=submit.SelectedItem;
            previousSubmit=submit.SelectedItem as string;
        };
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
        if (s.Attention(station.Now)) controls.Children.Add(Btn("Xác nhận báo động|确认警报", async () => { string employee = submit.Text; await Run(() => station.Acknowledge(s.Id, employee)); await Poll(true); }));
        f.Label($"{L("Nộp cho ngày|提交工作日")} {s.Date:dd/MM/yyyy} · {Shift(s.Shift)}");
        string attempt = Guid.NewGuid().ToString("N");
        var saved = await f.ShowSave(async () =>
        {
            if(formShift!=Current()){
                formShift=Current();submit.SelectedItem="";perform.SelectedItem="";
                throw new InvalidOperationException(L("Đã đổi ca. Vui lòng chọn lại người nộp và người thực hiện.|班次已更换，请重新选择提交人和执行人。"));
            }
            if (s.Submission != null && !await Authorize()) throw new ArgumentException("pin");
            string a = submit.Text, b = perform.Text, c = outcome.SelectedIndex == 1 ? "NO_DATA" : "COMPLETED", n = note.Text, why = reason?.Text ?? ""; var paths = files.ToArray();
            await Run(() => { station.Submit(s.Id, attempt, c, b, a, n, paths, why); station.Sync(); }); who = a;
        }, s.Submission == null ? "Nộp công việc|提交任务" : "Lưu bản sửa|保存修订"); if (saved) await Poll(true);
    }
    string Outcome(string code) => code == "NO_DATA" ? L("Không phát sinh|无发生") : L("Đã thực hiện|已完成");
    Task Open(string path) { if (!File.Exists(path) && !Directory.Exists(path)) throw new FileNotFoundException(L("Thiếu tệp|文件缺失"), path); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); return Task.CompletedTask; }
    async Task Editor(Job? j)
    {
        if (!await Authorize()) return;
        var f = new Form(this, j == null ? "Thêm công việc|新建任务" : "Sửa công việc|编辑任务");
        var original = j; j ??= new Job("TSK-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), ""); f.Label(j.Id);
        var name = f.Input("Tên công việc|任务名称", j.Name); var cn = f.Input("Tên tiếng Trung|中文名称", j.Chinese);
        var desc = f.Input("Mô tả|描述", j.Description); var zhDesc = f.Input("Mô tả tiếng Trung|中文描述", j.ChineseDescription);
        var department = f.Input("Bộ phận|部门", j.Department); var owner = f.Choice("Người phụ trách|负责人", state!.People.Where(p => p.Active).Select(p => p.Code).Append(j.Owner).Prepend("").Distinct(), j.Owner);
        var output = f.Input("Kết quả cần có|预期输出", j.Output); var zout = f.Input("Kết quả tiếng Trung|中文预期输出", j.ChineseOutput);
        var cycle = f.Choice("Chu kỳ|周期", ["D", "W", "M", "Q", "ONCE"], j.Cycle);
        var days = Bar(f.Fields); var checks = new List<CheckBox>();
        for (int i = 0; i < 7; i++) { var c = new CheckBox { Content = L(new[] { "T2|周一", "T3|周二", "T4|周三", "T5|周四", "T6|周五", "T7|周六", "CN|周日" }[i]), Margin = new(5), IsChecked = j.Rule == "" ? i < 6 : j.Rule.Split(',').Contains(Calendar.Weekdays[i]) }; checks.Add(c); days.Children.Add(c); }
        var md = f.Input("Ngày trong tháng (1,10,20)|月中日期（1,10,20）", j.Rule.Contains("DAY=") ? j.Rule.Split("DAY=")[^1] : "1");
        var last = new CheckBox { Content = L("Ngày cuối tháng|月末"), IsChecked = j.Rule == "LAST_DAY" }; f.Fields.Children.Add(last);
        var qm = f.Choice("Tháng trong quý|季度内月份", ["1", "2", "3"], j.Rule.StartsWith("MONTH=") ? j.Rule.Substring(6, 1) : "1");
        var once = f.Date("Ngày thực hiện một lần|单次日期", j.Rule.StartsWith("DATE=") && DateOnly.TryParse(j.Rule[5..], out var one) ? one : anchor);
        var sh = f.Choice("Ca áp dụng|适用班次", ["", "DAY", "NIGHT", "DAY,NIGHT"], j.Shifts);
        var time = f.Input("Giờ thông báo (HH:mm)|通知时间（HH:mm）", j.Time); var due = f.Input("Hạn hoàn thành (HH:mm)|截止时间（HH:mm）", j.Due); var offset = f.Choice("Hạn cách ngày làm việc|截止日期偏移", ["", "0", "1"], j.Offset);
        var req = f.Choice("Bắt buộc tệp|文件必需", ["", "YES", "NO"], j.Files); var ext = f.Input("Định dạng tệp|扩展名", j.Extensions);
        var reminder = f.Input("Nhắc lại sau (phút)|提醒间隔（分钟）", j.Reminder); var priority = f.Choice("Mức ưu tiên|优先级", ["", "HIGH", "NORMAL", "LOW"], j.Priority); var remark = f.Input("Ghi chú|备注", j.Note); var active = f.Choice("Kích hoạt|启用", ["NO", "YES"], j.Active);
        Job Draft()
        {
            var rule = cycle.Text switch { "M" => last.IsChecked == true ? "LAST_DAY" : "DAY=" + md.Text, "Q" => "MONTH=" + qm.Text + ";DAY=" + md.Text, "ONCE" => "DATE=" + once.SelectedDate?.ToString("yyyy-MM-dd"), _ => string.Join(",", checks.Select((c, i) => c.IsChecked == true ? Calendar.Weekdays[i] : null).Where(a => a != null)) };
            return j with { Name = name.Text.Trim(), Description = desc.Text, Chinese = cn.Text, ChineseDescription = zhDesc.Text, Department = department.Text, Owner = owner.Text, Cycle = cycle.Text, Rule = rule, Time = time.Text, Due = due.Text, Output = output.Text, ChineseOutput = zout.Text, Files = req.Text, Extensions = ext.Text.ToUpperInvariant(), Shifts = sh.Text, Active = active.Text, Priority = priority.Text, Note = remark.Text, Reminder = reminder.Text, Offset = offset.Text };
        }
        var preview = Text(""); f.Fields.Children.Add(Btn("Xem lịch sắp tới|预览排程", () =>
        {
            var job = Draft(); var lines = new List<string>(); var today = DateOnly.FromDateTime(station.LocalNow);
            for (int i = 0; i < 370 && lines.Count < 5; i++)
            {
                var date = today.AddDays(i); var plan = state.Plans.LastOrDefault(p => p.Effective <= date) ?? throw new ArgumentException("plan");
                if (!Calendar.Matches(job.Cycle, job.Rule, date)) continue;
                foreach (var shift in job.Shifts.Split(',')) { var scheduled = plan.Resolve(date, shift, Calendar.Clock(job.Time)); lines.Add($"{date:dd/MM} · {Shift(shift)} · {scheduled:dd/MM HH:mm}   {job.Deadline(date, scheduled):dd/MM HH:mm}"); }
            }
            preview.Text = string.Join("\n", lines) + "\n" + L("Ngày không tồn tại được bỏ qua.|不存在的日期将跳过。"); return Task.CompletedTask;
        })); f.Fields.Children.Add(preview);
        if (await f.ShowSave(async () => { var job = Draft(); await Run(() => { station.Propose(job, original); station.Sync(); }); })) await Poll(true);
    }
}
