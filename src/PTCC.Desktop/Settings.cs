using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Media;
namespace Gtm;

internal sealed partial class Main
{
    [DllImport("kernel32")] static extern uint SetThreadExecutionState(uint flags);
    void Settings()
    {
        var sections = new StackPanel(); body.Children.Add(sections);
        WrapPanel Section(string title, string description)
        {
            var p = new StackPanel(); p.Children.Add(Text(title, 19, true)); p.Children.Add(Text(description)); sections.Children.Add(Card(p)); return Bar(p);
        }
        var plan = state!.Plans.LastOrDefault(); var people = Section("Quản lý trạm|工作站管理", plan == null ? "Chọn lịch ca để bắt đầu theo dõi.|请选择班次方案以开始监控。" : $"{plan.Effective:dd/MM/yyyy} · {plan.Day:HH:mm} / {plan.Night:HH:mm}");
        people.Children.Add(Btn("Nhân viên|员工", Employees)); people.Children.Add(Btn("Lịch ca|班次方案", PlanEditor));
        people.Children.Add(Btn("Đổi PIN|更换 PIN", async () => { if (!await Authorize()) return; var f = new Form(this, "Đổi PIN|更换 PIN"); var a = f.Secret("PIN mới|新 PIN"); var b = f.Secret("Xác nhận PIN|确认 PIN"); await f.ShowSave(async () => { if (a.Password != b.Password) throw new ArgumentException("pinlength"); var pin = a.Password; await Run(() => station.Pin(pin)); }); }));
        people.Children.Add(Btn("Khóa quản lý|锁定管理", () => Run(station.Lock)));
        var data = Section("Excel và sao lưu|Excel 与备份", state.Error == "" ? L("Tệp đang dùng|当前文件") + " · " + state.Workbook : state.Error);
        data.Children.Add(Btn("Nơi lưu tệp nộp|附件位置", async () =>
        {
            if (!await Authorize()) return;
            var f = new Form(this, "Thư mục tệp nộp|附件目录"); f.Label("Dùng attachments hoặc một thư mục con, ví dụ attachments/Line1.|使用 attachments 或其子目录，例如 attachments/Line1。");
            var field = f.Input("Đường dẫn tương đối|相对路径", await Run(() => station.Get("attachmentRoot", "attachments")));
            await f.ShowSave(async () => { string rel = field.Text; await Run(() => station.AttachmentRoot(rel)); });
        }));
        data.Children.Add(Btn("Chọn Excel 2.0…|选择 Excel 2.0…", async () => { if (!await Authorize()) return; var pick = new OpenFileDialog { Filter = "Excel (*.xlsx)|*.xlsx" }; if (pick.ShowDialog(this) == true) { var path = pick.FileName; await Run(() => station.ChooseWorkbook(path)); await Poll(true); } }));
        data.Children.Add(Btn("Sửa đổi đang chờ|待处理修改", async () =>
        {
            var ids = await Run(station.PendingEdits); if (ids.Count == 0) { MessageBox.Show(this, L("Đã xử lý hết thay đổi.|所有修改已处理。"), "GTM"); return; }
            if (!await Authorize()) return;
            var f = new Form(this, "Sửa đổi đang chờ|待处理修改"); var entry = f.Choice("Mã công việc|任务编号", ids);
            f.Label("Hủy yêu cầu đang chờ để giữ định nghĩa hiện có trong Excel.|撤销待处理请求将保留 Excel 中现有的定义。");
            if (await f.ShowSave(async () => { string id = entry.Text; await Run(() => station.CancelEdit(id)); }, "Hủy yêu cầu đã chọn|撤销选中请求")) await Poll(true);
        }));
        data.Children.Add(Btn("Đồng bộ ngay|立即同步", () => Poll(true)));
        data.Children.Add(Btn("Sao lưu|备份", async () => { if (await Authorize()) MessageBox.Show(this, await Run(station.Backup), "GTM"); }));
        data.Children.Add(Btn("Khôi phục bản sao riêng…|恢复为独立副本…", async () =>
        {
            if (!await Authorize()) return; var pick = new OpenFileDialog { Filter = "GTM (*.zip)|*.zip" };
            if (pick.ShowDialog(this) != true) return; var folder = new OpenFolderDialog(); if (folder.ShowDialog(this) != true) return;
            if (MessageBox.Show(this, L("Sao lưu hiện trạng và khôi phục vào thư mục mới?|备份当前状态并恢复到新目录？"), "GTM", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var src = pick.FileName; var dst = folder.FolderName; MessageBox.Show(this, await Run(() => station.RestoreCopy(src, dst)), "GTM");
        }));
        var prefs = Section("Màn hình và giám sát|界面与监控", L("Nhắc lại sau|提醒间隔") + " " + Option("reminder", "10") + " " + L("phút|分钟"));
        var inline=new StackPanel{Margin=new(0,4,16,4),Width=340};
        prefs.Children.Add(inline);
        inline.Children.Add(Text("Ngôn ngữ|Language|语言",14,true));
        var locale=new ComboBox{ItemsSource=new[]{"Tiếng Việt","English","简体中文"},SelectedIndex=Array.IndexOf(new[]{"vi","en","zh"},Option("locale","vi")),MinHeight=34};
        inline.Children.Add(locale);
        inline.Children.Add(Text("Giao diện|Theme|主题",14,true));
        var appearance=new ComboBox{ItemsSource=new[]{L("Sáng|Light|浅色"),L("Tối|Dark|深色"),"Windows"},SelectedIndex=Array.IndexOf(new[]{"Light","Dark","Windows"},Option("theme","Light")),MinHeight=34};
        inline.Children.Add(appearance);
        inline.Children.Add(Text("Nhắc lại sau (phút)|Reminder interval (minutes)|提醒间隔（分钟）",14,true));
        var interval=new TextBox{Text=Option("reminder","10")};inline.Children.Add(interval);
        inline.Children.Add(Btn("Áp dụng|Apply|应用",async()=>{
            if(!await Authorize())return;
            string language=new[]{"vi","en","zh"}[locale.SelectedIndex],theme=new[]{"Light","Dark","Windows"}[appearance.SelectedIndex],minutes=interval.Text;
            await Run(()=>{station.Option("reminder",minutes);station.Option("locale",language);station.Option("theme",theme);});await Poll(true);
        }));
        var monitoring=Btn("Giám sát và khởi động|Monitoring and startup|监控与启动", Preferences); monitoring.VerticalAlignment=VerticalAlignment.Top; prefs.Children.Add(monitoring);
        var light = Section("LTD-1101J · Đèn xoay có còi|LTD-1101J · 声光警示灯", beacon.Connected ? "Mô phỏng đang kết nối.|模拟设备已连接。" : "Chưa cấu hình bộ điều khiển đèn. Loa máy tính có thể báo độc lập.|尚未配置控制器，电脑可独立播放提示音。");
        light.Children.Add(Btn("Thử âm báo|测试声音", () => { sound.Play(); return Task.CompletedTask; }));
        light.Children.Add(Btn(beacon.Connected ? "Ngắt mô phỏng|断开模拟设备" : "Kết nối mô phỏng|连接模拟设备", async () => { if (!await Authorize()) return; string mode = beacon.Connected ? "OFF" : "SIM"; await Run(() => station.Option("usb", mode)); await Poll(true); }));
    }
    async Task Employees()
    {
        if (!await Authorize()) return; var f = new Form(this, "Danh mục nhân viên|员工目录");
        var people = state!.People; var select = f.Choice("Chọn để sửa|选择编辑", people.Select(p => p.Code).Prepend(""));
        var code = f.Input("Mã nhân viên|员工编号"); var name = f.Input("Tên hiển thị|显示名称");
        var active = f.Choice("Kích hoạt|启用", ["YES", "NO"]);
        select.SelectionChanged += (_, _) => { var p = people.FirstOrDefault(p => p.Code == select.SelectedItem as string); code.Text = p?.Code ?? ""; code.IsReadOnly = p != null; name.Text = p?.Name ?? ""; active.SelectedIndex = p?.Active == false ? 1 : 0; };
        if (await f.ShowSave(async () => { var e = new Employee(code.Text.Trim(), name.Text.Trim(), active.SelectedIndex == 0); await Run(() => station.Employee(e)); })) await Poll(true);
    }
    async Task PlanEditor()
    {
        if (!await Authorize()) return; var f = new Form(this, "Lịch ca|班次方案");
        foreach (var p in state!.Plans) f.Label($"{p.Effective:dd/MM/yyyy}  ·  {p.Day:HH:mm} / {p.Night:HH:mm}");
        var date = f.Date("Ngày làm việc hiệu lực|生效工作日", DateOnly.FromDateTime(station.LocalNow).AddDays(state.Plans.Count == 0 ? 0 : 1));
        var preset = f.Choice("Mẫu ca|班次模板", ["08:00 / 20:00", "07:30 / 19:30", "07:00 / 19:00"]);
        var day = f.Input("Bắt đầu ca ngày|白班开始", "08:00"); var night = f.Input("Bắt đầu ca đêm|夜班开始", "20:00");
        preset.SelectionChanged += (_, _) => { var v = ((string)preset.SelectedItem).Split(" / "); day.Text = v[0]; night.Text = v[1]; };
        if (await f.ShowSave(async () =>
        {
            var p = new Plan(DateOnly.FromDateTime(date.SelectedDate ?? throw new ArgumentException("effective")), Calendar.Clock(day.Text), Calendar.Clock(night.Text));
            int count = state.Slots.Count(s => s.Date >= p.Effective && s.Scheduled > station.LocalNow && s.Submission == null);
            if (MessageBox.Show(f.Window, L("Số lượt sắp tới cần xét lại|需重新计算的未来任务数") + " · " + count, "GTM", MessageBoxButton.OKCancel) != MessageBoxResult.OK) throw new OperationCanceledException();
            await Run(() => station.AddPlan(p));
        })) await Poll(true);
    }
    async Task Preferences()
    {
        if (!await Authorize()) return; var f = new Form(this, "Tùy chỉnh|偏好设置");
        var lang = f.Choice("Ngôn ngữ|语言", ["Tiếng Việt", "English", "简体中文"], Option("locale", "vi") == "zh" ? "简体中文" : Option("locale", "vi") == "en" ? "English" : "Tiếng Việt");
        string[] themes = ["Light", "Dark", "Windows"]; var theme = f.Choice("Giao diện|主题", [L("Sáng|浅色"), L("Tối|深色"), "Windows"]); theme.SelectedIndex = Array.IndexOf(themes, Option("theme", "Light"));
        var reminder = f.Input("Nhắc lại sau (phút)|提醒间隔（分钟）", Option("reminder", "10"));
        var idle = f.Input("Về màn hình trực sau (phút, 0 = tắt)|自动返回值班页（分钟，0 关闭）", Option("idle", "0"));
        var keep = f.Input("Giữ bản sao và nhật ký (ngày)|备份与日志保留天数", Option("retention", "30"));
        var compact = f.Choice("Mật độ|密度", [L("Thoải mái|宽松"), L("Gọn|紧凑")]); compact.SelectedIndex = Option("density", "") == "compact" ? 1 : 0;
        CheckBox Check(string label, string key, string def) { var c = new CheckBox { Content = L(label), IsChecked = Option(key, def) == "ON", Margin = new(2, 8, 2, 4) }; f.Fields.Children.Add(c); return c; }
        var sound = Check("Bật âm báo|启用声音", "audio", "ON"); var awake = Check("Giữ máy thức khi theo dõi|监控时保持唤醒", "awake", "OFF");
        var startup = Check("Chạy sau khi đăng nhập Windows|登录 Windows 后启动", "startup", "OFF"); var large = Check("Chữ lớn|大字号", "large", "OFF"); large.IsChecked = Option("size", "") == "large";
        if(station.IsDemo){startup.IsEnabled=false;startup.IsChecked=false;startup.ToolTip=L("Chỉ cấu hình khởi động ở workspace sản xuất.|Configure startup in the production workspace.|请在生产工作区设置启动选项。");}
        f.Label("GTM cần máy đang chạy và đã đăng nhập.|GTM 需要电脑开机并已登录。");
        if (await f.ShowSave(async () =>
        {
            string r = reminder.Text, langCode = new[] { "vi", "en", "zh" }[lang.SelectedIndex], themeCode = themes[theme.SelectedIndex], audio = sound.IsChecked == true ? "ON" : "OFF", power = awake.IsChecked == true ? "ON" : "OFF", start = startup.IsChecked == true ? "ON" : "OFF", size = large.IsChecked == true ? "large" : "standard";
            if (!int.TryParse(idle.Text, out var minutes) || minutes < 0 || minutes > 1440 || !int.TryParse(keep.Text, out var days) || days is < 1 or > 3650) throw new ArgumentException(L("Kiểm tra khoảng thời gian.|请检查时间范围。"));
            string density = compact.SelectedIndex == 1 ? "compact" : "regular";
            await Run(() =>
            {
                station.Option("reminder", r); station.Retention(days); station.Option("idle", minutes.ToString()); station.Option("density", density); station.Option("locale", langCode); station.Option("theme", themeCode); station.Option("audio", audio); station.Option("awake", power); station.Option("size", size);
                if(!station.IsDemo){using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                if (start == "ON") key.SetValue("GTM", "\"" + Environment.ProcessPath + "\""); else key.DeleteValue("GTM", false); station.Option("startup", start);}
            });
        })) await Poll(true);
    }
}
