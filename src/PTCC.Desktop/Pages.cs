using System.Data;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
namespace Gtm;

internal sealed partial class Main
{
    int weekday = -1; DateOnly? historyFrom, historyTo;
    DataGrid GridView() => new() { RowHeight = Option("density", "") == "compact" ? 28 : 38, AutoGenerateColumns = false, MinHeight = 150, MaxHeight = Math.Max(270, ActualHeight - 300), Margin = new(0, 8, 0, 6) };
    void Col(DataGrid grid, string label, string path) => grid.Columns.Add(new DataGridTextColumn { Header = L(label), Binding = new Binding(path), MinWidth = 72 });
    void Search(WrapPanel bar, Action update)
    {
        search = new TextBox { Width = 190, Padding = new(7), Margin = new(3), Text = filter, ToolTip = L("Tìm kiếm · Ctrl+F|搜索 · Ctrl+F") };
        search.TextChanged += (_, _) => { filter = search.Text; update(); }; bar.Children.Add(search);
    }
    ComboBox Selector(WrapPanel bar, string label, string[] choices, int selected, Action<int> change)
    {
        var box = new ComboBox { ItemsSource = choices, SelectedIndex = selected, Margin = new(3), MinWidth = 86, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = L(label) };
        System.Windows.Automation.AutomationProperties.SetName(box, L(label)); box.SelectionChanged += (_, _) => change(box.SelectedIndex); bar.Children.Add(box); return box;
    }
    void TasksPage()
    {
        var grid = GridView(); Col(grid, "Mã|编号", "Id"); Col(grid, "Công việc|任务", "Title"); Col(grid, "Mã nhân viên|员工编号", "Owner"); Col(grid, "Ca|班次", "Shift"); Col(grid, "Giờ|时间", "Time"); Col(grid, "Trạng thái|状态", "Status");
        void Fill() => grid.ItemsSource = state!.Jobs.Where(j => (j.Id + " " + JobName(j) + " " + j.Owner).Contains(filter, StringComparison.OrdinalIgnoreCase))
            .Select(j => new { j.Id, Title = JobName(j), j.Owner, Shift = j.Shifts switch { "DAY" => Shift("DAY"), "NIGHT" => Shift("NIGHT"), "DAY,NIGHT" => L("Cả hai ca|Both shifts|两个班次"), _ => "—" }, j.Time, Status = state.PendingTasks.Contains(j.Id) ? L("Chờ ghi Excel|Excel pending|等待写入 Excel") : j.Active == "YES" ? L("Đang hoạt động|已启用") : L("Chưa kích hoạt|未启用"), Job = j }).ToList();
        body.Children.Add(Text("Thêm tên, chọn người phụ trách và lịch. Lưu nháp nếu chưa sẵn sàng lên lịch.|Enter a name, assignee and schedule. Save a draft if it is not ready to schedule.|输入名称，选择负责人和排程。尚未准备好时可保存草稿。",14));
        var bar = Bar(body);
        var add = Btn("+ Thêm công việc|+ Add task|+ 新建任务", () => Editor(null));
        Primary(add);
        bar.Children.Add(add);
        Search(bar, Fill);
        var actions = Bar(body);
        var activateButton = Btn("Kích hoạt|Activate|启用",async () =>
        {
            if (grid.SelectedItem is not {} row) return;
            var job = (Job)row.GetType().GetProperty("Job")!.GetValue(row)!;
            if (job.Active != "YES") await Editor(job, activate:true);
            else if (await Authorize())
            {
                await Run(() => { station.Propose(job with { Active="NO" }, job); station.Sync(); });
                await Poll(true);
            }
        });
        actions.Children.Add(activateButton);
        grid.SelectionChanged += (_,_) =>
        {
            var job = grid.SelectedItem?.GetType().GetProperty("Job")?.GetValue(grid.SelectedItem) as Job;
            activateButton.IsEnabled = job != null && !state!.PendingTasks.Contains(job.Id);
            activateButton.Content = job?.Active == "YES" ? L("Tạm dừng|Deactivate|停用") : L("Kích hoạt|Activate|启用");
        };
        activateButton.IsEnabled = false;
        async Task EditSelected() { if (grid.SelectedItem is { } item) await Editor((Job)item.GetType().GetProperty("Job")!.GetValue(item)!); }
        actions.Children.Add(Btn("Nhân bản|Duplicate|复制任务", async () =>
        {
            if (grid.SelectedItem is { } item) await Editor((Job)item.GetType().GetProperty("Job")!.GetValue(item)!, true);
        }));
        actions.Children.Add(Btn("Sửa công việc|编辑任务", EditSelected)); grid.MouseDoubleClick += async (_, _) => { try { await EditSelected(); } catch (Exception e) { Error(e); } };
        actions.Children.Add(Btn("Lưu trữ công việc|归档任务", async () =>
        {
            if (grid.SelectedItem is not { } item || !await Authorize()) return;
            var job = (Job)item.GetType().GetProperty("Job")!.GetValue(item)!;
            var future = state!.Slots.Count(s => s.Job.Id == job.Id && s.Scheduled > station.LocalNow && s.Submission == null);
            if (MessageBox.Show(this, $"{job.Id} · {JobName(job)}\n{L("Lượt sắp tới sẽ bỏ|将取消的未来任务")} · {future}\n{L("Giữ lịch sử và khóa mã công việc này?|保留历史并封存此任务编号？")}", "GTM", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            await Run(() => { station.Archive(job); station.Sync(); }); await Poll(true);
        }));
        Fill(); body.Children.Add(grid);
    }
    bool Match(Slot s, string tag) => tag switch
    {
        "done" => s.Submission != null,
        "attention" => s.Attention(station.Now),
        "ack" => s.Acknowledged != null && s.Submission == null,
        "late" => s.Late(station.Now),
        "future" => s.Scheduled > station.LocalNow,
        "sync" => state!.Waiting.Contains(s.Id),
        _ => true
    };
    string Mark(Slot s) => s.Submission != null ? "✓" : s.Late(station.Now) ? "!" : s.Attention(station.Now) ? "●" : s.Acknowledged != null ? "◐" : "○";
    void Dashboard()
    {
        var first = new DateOnly(anchor.Year, anchor.Month, 1);
        var start = scope == "week" ? Calendar.Monday(anchor) : scope == "month" ? first : new DateOnly(anchor.Year, 1 + 3 * ((anchor.Month - 1) / 3), 1);
        var end = scope == "week" ? start.AddDays(6) : start.AddMonths(scope == "month" ? 1 : 3).AddDays(-1);
        var days = Enumerable.Range(0, end.DayNumber - start.DayNumber + 1).Select(i => start.AddDays(i)).Where(d => weekday < 0 || ((int)d.DayOfWeek + 6) % 7 == weekday).ToArray();
        var bar = Bar(body); bar.Children.Add(Btn("‹", () => PageDate(-1))); bar.Children.Add(Btn("›", () => PageDate(1)));
        var date = DateField(anchor.ToDateTime(TimeOnly.MinValue)); date.SelectedDateChanged += async (_, _) => { if (date.SelectedDate is { } dt) { anchor = DateOnly.FromDateTime(dt); await RangeChanged(); } }; bar.Children.Add(date);
        bar.Children.Add(Btn("Hôm nay|Today|今天", async () => { anchor = Current()?.Item1 ?? DateOnly.FromDateTime(station.LocalNow); await RangeChanged(); }));
        string[] scopes = ["week", "month", "quarter"]; Selector(bar, "Khoảng thời gian|期间", [L("Tuần|周"), L("Tháng|月"), L("Quý|季")], Array.IndexOf(scopes, scope), i => { scope = scopes[i]; Render(); });
        var monday = Calendar.Monday(first); int weekCount = (first.AddMonths(1).AddDays(-1).DayNumber - monday.DayNumber) / 7 + 1;
        Selector(bar, "Tuần trong tháng|月内周", Enumerable.Range(0, weekCount).Select(i => $"W{i + 1}  {monday.AddDays(7 * i):dd/MM}–{monday.AddDays(7 * i + 6):dd/MM}").ToArray(), (anchor.DayNumber - monday.DayNumber) / 7, i => { anchor = monday.AddDays(i * 7 + 3); scope = "week"; Render(); });
        Selector(bar, "Thứ|星期", new[] { L("Mọi thứ|全部星期") }.Concat(Calendar.Weekdays).ToArray(), weekday + 1, i => { weekday = i - 1; Render(); });
        var current = state!.Slots.Where(s => s.Date == anchor && (shift == "" || s.Shift == shift)).ToList();
        var tiles = Bar(body); foreach (var (key, label) in new[] { ("", "Tổng|全部"), ("done", "Đã nộp|已提交"), ("attention", "Cần nhận|待确认"), ("ack", "Đã nhận|已确认"), ("late", "Quá hạn|逾期"), ("future", "Sắp tới|待执行"), ("sync", "Chờ Excel|待同步") })
        {
            var b = Btn($"{L(label)}  {current.Count(s => Match(s, key))}", () => { metric = key; Render(); return Task.CompletedTask; }); if (metric == key) b.FontWeight = FontWeights.Bold; tiles.Children.Add(b);
        }
        var grid = GridView(); var dateSlots = new Dictionary<(int, int), Slot>(); var jobs = new List<Job>();
        var empty = Text("Không có lượt trong phạm vi đang xem. Đổi bộ lọc hoặc thêm công việc.|No work in this view. Change the filters or add a task.|当前范围内暂无任务。请调整筛选条件或新建任务。");
        void Fill()
        {
            var table = new DataTable(); foreach (var col in grid.Columns.ToList()) grid.Columns.Remove(col);
            string[] fixedHeaders = [L("Công việc|任务"), L("Người phụ trách|负责人"), L("Ca|班次"), L("Giờ|时间")];
            int colIndex = 0; foreach (var label in fixedHeaders.Concat(days.Select(d => (d == anchor ? "▸ " : "") + d.ToString("ddd\ndd/MM", System.Globalization.CultureInfo.GetCultureInfo(Option("locale", "vi") == "en" ? "en-US" : Option("locale", "vi") == "vi" ? "vi-VN" : "zh-CN")))))
            {
                string key = "C" + colIndex++; table.Columns.Add(key); Col(grid, label, key);
                if (colIndex > 4 && grid.Columns[^1] is DataGridTextColumn dayColumn)
                {
                    var style = new Style(typeof(TextBlock), (Style)Application.Current.FindResource(typeof(TextBlock)));
                    style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Center));
                    style.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
                    foreach (var (mark, brush) in new[] { ("✓", "Success"), ("!", "Danger"), ("●", "Warning"), ("◐", "Info"), ("○", "Muted") })
                    {
                        var trigger = new DataTrigger { Binding = new Binding(key), Value = mark };
                        trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(brush)));
                        style.Triggers.Add(trigger);
                    }
                    dayColumn.ElementStyle = style;
                }
            }
            dateSlots.Clear(); jobs.Clear();
            foreach (var g in state.Slots.Where(s => days.Contains(s.Date) && (shift == "" || shift == s.Shift) && (employeeFilter == "" || employeeFilter == s.Job.Owner) && JobName(s.Job).Contains(filter, StringComparison.OrdinalIgnoreCase)).GroupBy(s => (s.Job.Id, s.Shift)))
            {
                if (metric != "" && !g.Any(s => s.Date == anchor && Match(s, metric))) continue;
                var j = g.First().Job; var row = table.NewRow(); row[0] = JobName(j); row[1] = j.Owner; row[2] = Shift(g.Key.Shift); row[3] = j.Time;
                foreach (var s in g) { int col = 4 + Array.IndexOf(days, s.Date); row[col] = Mark(s); dateSlots[(jobs.Count, col)] = s; }
                table.Rows.Add(row); jobs.Add(j);
            }
            empty.Visibility = table.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            grid.ItemsSource = table.DefaultView; grid.FrozenColumnCount = Math.Min(4, grid.Columns.Count); grid.CanUserSortColumns = false; grid.CanUserReorderColumns = false;
        }
        var filters = Bar(body); Search(filters, Fill); CommonFilters(filters, Fill); Fill(); grid.SelectionUnit = DataGridSelectionUnit.Cell;
        async Task InspectCell()
        {
            if (grid.CurrentCell.Item is not DataRowView r) return; int row = r.Row.Table.Rows.IndexOf(r.Row), col = grid.CurrentCell.Column.DisplayIndex;
            if (col == 0) await Editor(state.Jobs.FirstOrDefault(j => j.Id == jobs[row].Id) ?? jobs[row]);
            else if (dateSlots.TryGetValue((row, col), out var s)) await Inspect(s);
        }
        grid.PreviewMouseLeftButtonUp += async (_, e) => { if (e.OriginalSource is not DependencyObject o || AncestorCell(o) == null) return; try { await InspectCell(); } catch (Exception ex) { Error(ex); } };
        grid.PreviewKeyDown += async (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; try { await InspectCell(); } catch (Exception ex) { Error(ex); } } };
        body.Children.Add(grid); body.Children.Add(empty); body.Children.Add(Text("○ Theo lịch    ● Cần nhận    ◐ Đã nhận    ✓ Đã nộp    ! Quá hạn|○ 已计划    ● 待确认    ◐ 已确认    ✓ 已提交    ! 逾期", 14));
    }
    static DataGridCell? AncestorCell(DependencyObject? item)
    {
        while (item is Visual && item is not DataGridCell) item = VisualTreeHelper.GetParent(item); return item as DataGridCell;
    }
    async Task PageDate(int sign) { anchor = scope == "week" ? anchor.AddDays(7 * sign) : anchor.AddMonths(sign * (scope == "quarter" ? 3 : 1)); await RangeChanged(); }
    async Task RangeChanged()
    {
        try
        {
            var today = DateOnly.FromDateTime(station.LocalNow);
            var begin = new DateOnly(anchor.Year, 1 + 3 * ((anchor.Month - 1) / 3), 1); var end = begin.AddMonths(3).AddDays(6);
            if (end >= today) { await Run(() => station.Generate(begin < today ? today : begin, end)); await Poll(true); } else Render();
        }
        catch (Exception ex) { Error(ex); }
    }
    void CommonFilters(WrapPanel bar, Action fill)
    {
        string[] shifts = ["", "DAY", "NIGHT"]; Selector(bar, "Lọc ca|筛选班次", [L("Mọi ca|全部班次"), Shift("DAY"), Shift("NIGHT")], Array.IndexOf(shifts, shift), i => { shift = shifts[i]; fill(); });
        var employees = state!.People.Select(p => p.Code).Prepend("").ToArray(); Selector(bar, "Nhân viên|员工", employees.Select(e => e == "" ? L("Mọi nhân viên|全部员工") : e).ToArray(), Array.IndexOf(employees, employeeFilter), i => { employeeFilter = employees[i]; fill(); });
    }
    string resultFilter = ""; bool lateOnly; int syncFilter;
    void History()
    {
        var grid = GridView(); Col(grid, "Ngày làm việc|工作日", "Date"); Col(grid, "Ca|班次", "Shift"); Col(grid, "Công việc|任务", "Title"); Col(grid, "Giờ hẹn|计划时间", "At"); Col(grid, "Người thực hiện|执行人", "Performer"); Col(grid, "Người nộp|提交人", "Submitter"); Col(grid, "Kết quả|结果", "Outcome"); Col(grid, "Ghi chú|备注", "Note");
        void Fill() => grid.ItemsSource = state!.Slots.Where(s => s.Scheduled <= station.LocalNow && (syncFilter == 0 || state!.Waiting.Contains(s.Id) == (syncFilter == 1)) && (historyFrom == null || s.Date >= historyFrom) && (historyTo == null || s.Date <= historyTo) && (shift == "" || s.Shift == shift) && (resultFilter == "" || s.Submission?.Outcome == resultFilter) && (!lateOnly || s.Deadline is { } due && s.Submission is { } r && Calendar.Local(r.Submitted) > due) && (employeeFilter == "" || employeeFilter == s.Job.Owner || employeeFilter == s.Submission?.Performer || employeeFilter == s.Submission?.Submitter) &&
            ($"{JobName(s.Job)} {s.Job.Id} {s.Job.Owner} {s.Submission?.Note} {s.Submission?.Performer} {s.Submission?.Submitter}").Contains(filter, StringComparison.OrdinalIgnoreCase)).OrderByDescending(s => s.Scheduled)
            .Select(s => new { s.Id, Date = s.Date.ToString("dd/MM/yyyy"), Shift = Shift(s.Shift), Title = JobName(s.Job), At = s.Scheduled.ToString("dd/MM HH:mm"), Performer = s.Submission?.Performer, Submitter = s.Submission?.Submitter, Outcome = s.Submission == null ? L("Chưa nộp|未提交") : Outcome(s.Submission.Outcome), Note = s.Submission?.Note }).ToList();
        var bar = Bar(body); Search(bar, Fill); CommonFilters(bar, Fill);
        foreach (var from in new[] { true, false }) { var date = new DatePicker { ToolTip = L(from ? "Từ ngày|开始日期" : "Đến ngày|结束日期"), SelectedDate = (from ? historyFrom : historyTo)?.ToDateTime(TimeOnly.MinValue) }; date.SelectedDateChanged += (_, _) => { DateOnly? d = date.SelectedDate is { } x ? DateOnly.FromDateTime(x) : null; if (from) historyFrom = d; else historyTo = d; Fill(); }; bar.Children.Add(date); }
        Selector(bar, "Excel", new[] { L("Tất cả|All|全部"), L("Chờ ghi Excel|Excel pending|等待写入 Excel"), L("Đã ghi Excel|Excel synchronized|Excel 已同步") }, syncFilter, i => { syncFilter = i; Fill(); });
        string[] results = ["", "COMPLETED", "NO_DATA"]; Selector(bar, "Kết quả|结果", [L("Mọi kết quả|全部结果"), Outcome("COMPLETED"), Outcome("NO_DATA")], Array.IndexOf(results, resultFilter), i => { resultFilter = results[i]; Fill(); });
        var late = new CheckBox { Content = L("Nộp muộn|逾期提交"), IsChecked = lateOnly, Margin = new(4) }; late.Click += (_, _) => { lateOnly = late.IsChecked == true; Fill(); }; bar.Children.Add(late); Fill(); body.Children.Add(grid);
        body.Children.Add(Btn("Dấu trạng thái từ sổ cũ|旧表状态记录", async () =>
        {
            var rows = await Run(station.Legacy);
            if (rows.Count == 0) { MessageBox.Show(this, L("Chưa nhập sổ lịch sử cũ.|尚无旧表历史记录。"), "GTM"); return; }
            var f = new Form(this, "Lịch sử từ Excel|Excel 历史记录"); f.Label("Nguồn cũ chưa ghi ca và người thao tác.|旧表未记录班次与操作员。"); var view = GridView();
            Col(view, "Sổ|表", "Sheet"); Col(view, "Dòng|行", "Row"); Col(view, "Ngày|日期", "Date"); Col(view, "Công việc|任务", "Task"); Col(view, "Dấu|状态", "Marker"); view.ItemsSource = rows; f.Fields.Children.Add(view);
            await f.ShowSave(() => Task.CompletedTask, "Xong|完成");
        }));
        async Task Details() { if (grid.SelectedItem?.GetType().GetProperty("Id")?.GetValue(grid.SelectedItem) is string id) await Inspect(state!.Slots.Single(s => s.Id == id)); }
        grid.MouseDoubleClick += async (_, _) => { try { await Details(); } catch (Exception e) { Error(e); } }; body.Children.Add(Btn("Xem chi tiết|查看详情", Details));
    }
}
