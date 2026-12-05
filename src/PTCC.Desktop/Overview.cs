using Microsoft.Win32;
namespace Gtm;

internal sealed partial class Main
{
    DateOnly analysisFrom = DateOnly.FromDateTime(Calendar.Local(DateTimeOffset.UtcNow)).AddDays(-6);
    DateOnly analysisTo = DateOnly.FromDateTime(Calendar.Local(DateTimeOffset.UtcNow));
    List<AnalysisRow> analysisRows = [], previousRows = [];
    (int Count,DateTimeOffset? Oldest) queueInfo;
    int excludedLegacy;DateTimeOffset comparisonInstant;
    string analyticalShift = "", analyticalTask = "", analyticalDepartment = "", analyticalAssignee = "", analyticalPerformer = "";
    bool showTables = true, showExtras = true;
    int cardColumns = 4;
    string[] panelOrder=["date","shift","task","assignee","performer"];
    IEnumerable<AnalysisRow> Filter(IEnumerable<AnalysisRow> rows) => rows.Where(r =>
        (analyticalShift == "" || r.Slot.Shift == analyticalShift) &&
        (analyticalTask == "" || r.Slot.Job.Id == analyticalTask) &&
        (analyticalDepartment == "" || r.Slot.Job.Department == analyticalDepartment) &&
        (analyticalAssignee == "" || r.Slot.Job.Owner == analyticalAssignee) &&
        (analyticalPerformer == "" || r.Slot.Submission?.Performer == analyticalPerformer));
    sealed record SavedView(DateOnly From, DateOnly To, string Shift, string Task, string Department, string Assignee, string Performer, bool Tables, bool Extras, int Columns,string[]? Order=null);

    async Task LoadOverview()
    {
        try
        {
            int length = analysisTo.DayNumber - analysisFrom.DayNumber + 1;
            var data = await Run(() => (Current: station.Analysis(analysisFrom, analysisTo), Previous: station.Analysis(analysisFrom.AddDays(-length), analysisFrom.AddDays(-1))));
            var today=DateOnly.FromDateTime(station.LocalNow);
            comparisonInstant=analysisFrom<=today&&analysisTo>=today?station.Now.AddDays(-length):station.Now;
            excludedLegacy=await Run(()=>station.Legacy().Count(r=>DateTime.TryParse(r.Date,out var at)&&DateOnly.FromDateTime(at)>=analysisFrom&&DateOnly.FromDateTime(at)<=analysisTo&&(analyticalTask==""||r.Task==analyticalTask)));
            queueInfo=await Run(station.OutboxStatus);analysisRows = Filter(data.Current).ToList(); previousRows = Filter(data.Previous).ToList(); OverviewContent();
        }
        catch (Exception ex) { Error(ex); }
    }
    void Overview()
    {
        var bar = Bar(body);
        var from = DateField(analysisFrom.ToDateTime(TimeOnly.MinValue));
        var to = DateField(analysisTo.ToDateTime(TimeOnly.MinValue));
        bar.Children.Add(from); bar.Children.Add(to);
        bar.Children.Add(Btn("Áp dụng|Apply|应用", async () =>
        {
            analysisFrom = DateOnly.FromDateTime(from.SelectedDate ?? DateTime.Today); analysisTo = DateOnly.FromDateTime(to.SelectedDate ?? DateTime.Today);
            if (analysisTo < analysisFrom) throw new ArgumentException(L("Kiểm tra khoảng ngày|Check the date range|请检查日期范围"));
            await LoadOverview();
        }));
        var filters = Bar(body);
        void Choice(string label, IEnumerable<string> options, string value, Action<string> set)
        {
            var values = options.Prepend("").Distinct().ToArray(); var selected = Array.IndexOf(values, value);
            Selector(filters, label, values.Select(v => v == "" ? L("Tất cả|All|全部") : v is "DAY" or "NIGHT"?Shift(v):v).ToArray(), Math.Max(0, selected), i => { set(values[i]); _ = LoadOverview(); });
        }
        Choice("Ca|Shift|班次", ["DAY", "NIGHT"], analyticalShift, v => analyticalShift = v);
        Choice("Công việc|Task|任务", state!.Jobs.Select(j => j.Id), analyticalTask, v => analyticalTask = v);
        Choice("Bộ phận|Department|部门", state.Jobs.Select(j => j.Department), analyticalDepartment, v => analyticalDepartment = v);
        Choice("Người phụ trách|Assignee|负责人", state.People.Select(p => p.Code), analyticalAssignee, v => analyticalAssignee = v);
        Choice("Người thực hiện|Performed by|执行人", state.People.Select(p => p.Code), analyticalPerformer, v => analyticalPerformer = v);
        foreach (var preset in new[] { "today", "week", "month", "quarter" })
        {
            filters.Children.Add(Btn(L(preset switch { "today" => "Hôm nay|Today|今天", "week" => "Tuần này|This week|本周", "month" => "Tháng này|This month|本月", _ => "Quý này|This quarter|本季度" }), () =>
            {
                var today = DateOnly.FromDateTime(station.LocalNow);
                analysisFrom = preset switch { "week" => Calendar.Monday(today), "month" => new(today.Year, today.Month, 1), "quarter" => new(today.Year, 1 + 3 * ((today.Month - 1) / 3), 1), _ => today };
                analysisTo = preset switch { "week" => analysisFrom.AddDays(6), "month" => analysisFrom.AddMonths(1).AddDays(-1), "quarter" => analysisFrom.AddMonths(3).AddDays(-1), _ => today };
                Render(); return Task.CompletedTask;
            }));
        }
        filters.Children.Add(Btn("Xóa bộ lọc|Reset filters|重置筛选", () => { analyticalShift = analyticalTask = analyticalDepartment = analyticalAssignee = analyticalPerformer = ""; Render(); return Task.CompletedTask; }));
        filters.Children.Add(Btn("Bố cục và chế độ xem|Layout and saved views|布局与保存视图", CustomizeOverview));
        overviewPanel = new StackPanel(); body.Children.Add(overviewPanel);
        _ = LoadOverview();
    }
    StackPanel overviewPanel = new();
    string MetricName(string code) => L(code switch
    {
        "completion" => "Hoàn thành đến hiện tại|Completion to date|截至目前完成率",
        "ontime" => "Hoàn thành đúng hạn|On-time compliance|按时完成率",
        "pending" => "Chờ nộp|Awaiting submission|待提交",
        "overdue" => "Quá hạn chưa nộp|Overdue open|逾期待提交",
        "planned" => "Theo kế hoạch|Planned|计划任务",
        "started" => "Đã đến giờ|Started obligations|已到期任务",
        "submitted" => "Đã nộp|Submitted|已提交",
        "period" => "Tiến độ cả kỳ|Period completion|期间完成率",
        "attention" => "Chờ nộp|Awaiting submission|待提交",
        "compliance" => "Tuân thủ hạn nộp|Deadline compliance|截止达标率",
        "upcoming" => "Sắp tới|Upcoming|即将开始",
        "late" => "Nộp muộn|Late submissions|逾期提交",
        "nodata" => "Không phát sinh|No applicable records|无相关记录",
        "substitute" => "Thực hiện thay|Substitute execution|代为执行",
        _ => "Thời gian bất thường|Anomalous timing|时间异常"
    });
    void OverviewContent()
    {
        overviewPanel.Children.Clear();
        overviewPanel.Children.Add(Text($"{analysisFrom:dd/MM/yyyy}–{analysisTo:dd/MM/yyyy} · {analysisRows.Count} {L("lượt công việc|occurrences|项任务")} · {string.Join(" · ",new[]{analyticalShift,analyticalTask,analyticalDepartment,analyticalAssignee,analyticalPerformer}.Where(s=>s!=""))}",13));
        overviewPanel.Children.Add(Text($"{L("Dấu lịch sử chưa rõ ca, loại khỏi các tỷ lệ|Legacy markers with unknown shift, excluded from rates|班次不明的历史标记，不计入比率")} · {excludedLegacy}",12));
        var metrics = Analytics.Calculate(analysisRows, station.Now);
        var previous = Analytics.Calculate(previousRows, comparisonInstant).ToDictionary(m => m.Code);
        var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = cardColumns, Margin = new(0, 12, 0, 12) };
        foreach (var metric in metrics.Take(4))
        {
            var p = new StackPanel(); p.Children.Add(Text(MetricName(metric.Code), 13));
            p.Children.Add(Text(metric.Denominator == null ? metric.Numerator.ToString() : metric.Percent is { } rate ? $"{rate:0.#}%" : "—", 36, true));
            if (metric.Denominator != null) p.Children.Add(Text($"{metric.Numerator} / {metric.Denominator}", 13));
            var prev = previous[metric.Code];
            string comparison = metric.Denominator != null
                ? metric.Percent is { } current && prev.Percent is { } before ? $"{current - before:+0.#;-0.#;0} pp" : "—"
                : $"{metric.Numerator - prev.Numerator:+0;-0;0}";
            p.Children.Add(Text(L("So với kỳ trước|Versus previous period|与上一期间相比") + " · " + comparison, 12));
            p.Children.Add(Btn("Xem lượt công việc|View records|查看记录", () => AnalyticalRecords(metric.Records)));
            var card = Card(p); card.Margin = new(0, 0, 12, 0); cards.Children.Add(card);
        }
        overviewPanel.Children.Add(cards);
        var timing = Bar(overviewPanel);
        foreach (bool acknowledgement in new[] { false })
        {
            var durations = Analytics.Duration(analysisRows, acknowledgement);
            var ids = analysisRows.Where(row =>
                (acknowledgement ? row.FirstAck : row.FirstSubmit) is { } stamp &&
                Calendar.Local(stamp) >= row.Slot.Scheduled).Select(row => row.Slot.Id).ToArray();
            string label = acknowledgement
                ? L("Thời gian đến lúc nhận|Time to acknowledgement|确认耗时")
                : L("Thời gian đến lúc nộp|Time to submission|提交耗时");
            string values = durations.Median is { } median
                ? $"{TimeSpan.FromSeconds(median):g} / {TimeSpan.FromSeconds(durations.P90!.Value):g}"
                : "—";
            timing.Children.Add(Btn($"{label} · {values} · {durations.Coverage}/{analysisRows.Count}", () => AnalyticalRecords(ids)));
        }
        overviewPanel.Children.Add(Text("Trung vị / P90 · số lượt có thời gian hợp lệ|Median / P90 · records with valid timestamps|中位数 / P90 · 时间有效的记录数", 12));
        var groups = new TabControl();
        foreach (var dimension in panelOrder)
        {
            string label = dimension switch { "date" => "Theo ngày|By date|按日期", "shift" => "Theo ca|By shift|按班次", "task" => "Theo công việc|By task|按任务", "assignee" => "Người được giao|Assigned employee|负责人", _ => "Người thực hiện|Declared performer|执行人" };
            string Key(AnalysisRow r) => dimension switch { "date" => r.Slot.Date.ToString("yyyy-MM-dd"), "shift" => Shift(r.Slot.Shift), "task" => r.Slot.Job.Id+" · "+JobName(r.Slot.Job), "assignee" => r.Slot.Job.Owner, _ => r.Slot.Submission?.Performer ?? "—" };
            var grid = GridView(); Col(grid, label, "Name"); Col(grid, "Kế hoạch|Planned|计划", "Planned"); Col(grid, "Đến giờ|Started|已到期", "Started"); Col(grid, "Đã nộp|Submitted|已提交", "Submitted"); Col(grid, "Quá hạn|Overdue|逾期", "Overdue"); Col(grid, "Đúng hạn|On time|按时", "OnTime");
            var buckets=analysisRows.GroupBy(Key).Select(g=>(Key:g.Key,Rows:g.ToList()));
            if(dimension=="date"){
                buckets=Enumerable.Range(0,analysisTo.DayNumber-analysisFrom.DayNumber+1).Select(i=>{
                    var date=analysisFrom.AddDays(i);return(Key:date.ToString("yyyy-MM-dd"),Rows:analysisRows.Where(r=>r.Slot.Date==date).ToList());
                });
            }
            var data = buckets.Select(g =>
            {
                var m = Analytics.Calculate(g.Rows, station.Now).ToDictionary(x => x.Code);
                return new { Name = g.Key, Planned = m["planned"].Numerator, Started = m["started"].Numerator, Submitted = m["submitted"].Numerator, Overdue = m["overdue"].Numerator, OnTime = $"{m["ontime"].Numerator}/{m["ontime"].Denominator}", Ids = g.Rows.Select(r => r.Slot.Id).ToArray() };
            }).ToList(); grid.ItemsSource = data;
            grid.MouseDoubleClick += async (_, _) => { if (grid.SelectedItem is { } row) await AnalyticalRecords((string[])row.GetType().GetProperty("Ids")!.GetValue(row)!); };
            groups.Items.Add(new TabItem { Header = L(label), Content = grid });
        }
        if (showTables) overviewPanel.Children.Add(groups);
        var other = Bar(overviewPanel); other.Visibility = showExtras ? Visibility.Visible : Visibility.Collapsed; foreach (var m in metrics.Skip(4)) other.Children.Add(Btn($"{MetricName(m.Code)} · {m.Numerator}", () => AnalyticalRecords(m.Records)));
        var backlog=new StackPanel();backlog.Children.Add(Text("Việc chờ lâu nhất|Oldest pending work|等待最久的任务",16,true));
        foreach(var row in analysisRows.Where(r=>r.FirstSubmit==null&&r.Slot.Scheduled<=station.LocalNow).OrderBy(r=>r.Slot.Scheduled).Take(5))
            backlog.Children.Add(Btn($"{row.Slot.Scheduled:dd/MM HH:mm} · {JobName(row.Slot.Job)}",()=>Inspect(row.Slot)));
        overviewPanel.Children.Add(Card(backlog));
        var sync=Bar(overviewPanel);
        sync.Children.Add(Text($"{L("Chờ ghi Excel|Excel operations pending|等待写入 Excel")} · {queueInfo.Count} · {queueInfo.Oldest?.ToLocalTime():g}"));
        sync.Children.Add(Btn("Thử ghi lại|Retry sync|重试同步",()=>Poll(true)));
        overviewPanel.Children.Add(Text(L("Tỷ lệ hoàn thành dùng những lượt đã đến giờ. Đúng hạn dùng nghĩa vụ có hạn đã qua; lượt chưa nộp được tính vào mẫu số.|Completion uses started obligations. Compliance includes all matured deadlines, including unsubmitted work.|完成率仅含已到期任务。按时率包含所有已过截止时间的任务，包括未提交项。"), 13));
    }
    async Task CustomizeOverview()
    {
        var f = new Form(this, "Bố cục và chế độ xem|Layout and saved views|布局与保存视图");
        var tables = new CheckBox { Content = L("Bảng phân tích|Analysis tables|分析表格"), IsChecked = showTables };
        var extras = new CheckBox { Content = L("Chỉ số bổ sung|Additional metrics|其他指标"), IsChecked = showExtras };
        f.Fields.Children.Add(tables); f.Fields.Children.Add(extras);
        var order=panelOrder.ToList();var ordering=new ListBox{ItemsSource=order,Height=140,SelectedIndex=0};
        f.Fields.Children.Add(ordering);
        var reorder=Bar(f.Fields);
        foreach(int delta in new[]{-1,1})reorder.Children.Add(Btn(delta<0?"Lên|Move up|上移":"Xuống|Move down|下移",()=>{
            int index=ordering.SelectedIndex,next=index+delta;
            if(index>=0&&next>=0&&next<order.Count){(order[index],order[next])=(order[next],order[index]);ordering.ItemsSource=order.ToArray();ordering.SelectedIndex=next;}
            return Task.CompletedTask;
        }));
        var width = f.Choice("Số thẻ mỗi hàng|Cards per row|每行卡片", ["2", "4"], cardColumns.ToString());
        var name = f.Input("Tên chế độ xem|View name|视图名称");
        var saved = await Run(station.Views);
        var select = f.Choice("Chế độ đã lưu|Saved views|已保存视图", saved.Keys.Prepend(""));
        f.Fields.Children.Add(Btn("Mở chế độ xem|Load view|加载视图", () =>
        {
            if (saved.TryGetValue(select.Text, out var json))
            {
                var v = System.Text.Json.JsonSerializer.Deserialize<SavedView>(json)!;
                analysisFrom = v.From; analysisTo = v.To; analyticalShift = v.Shift; analyticalTask = v.Task; analyticalDepartment = v.Department;
                analyticalAssignee = v.Assignee; analyticalPerformer = v.Performer; showTables = v.Tables; showExtras = v.Extras; cardColumns = v.Columns;panelOrder=v.Order??["date","shift","task","assignee","performer"];
                f.Window.Close(); Render();
            }
            return Task.CompletedTask;
        }));
        f.Fields.Children.Add(Btn("Bố cục mặc định|Default layout|默认布局", () => { tables.IsChecked = extras.IsChecked = true; width.SelectedItem = "4"; return Task.CompletedTask; }));
        if (await f.ShowSave(async () =>
        {
            showTables = tables.IsChecked == true; showExtras = extras.IsChecked == true; cardColumns = int.Parse(width.Text);panelOrder=order.ToArray();
            if (!string.IsNullOrWhiteSpace(name.Text))
            {
                var view = new SavedView(analysisFrom, analysisTo, analyticalShift, analyticalTask, analyticalDepartment, analyticalAssignee, analyticalPerformer, showTables, showExtras, cardColumns,panelOrder);
                string label = name.Text, json = System.Text.Json.JsonSerializer.Serialize(view);
                await Run(() => station.SaveView(label, json));
            }
        })) Render();
    }
    async Task AnalyticalRecords(IReadOnlyList<string> ids)
    {
        var selected = analysisRows.Where(r => ids.Contains(r.Slot.Id)).ToList();
        var f = new Form(this, "Các lượt đóng góp|Contributing records|统计记录");
        var grid = GridView(); Col(grid, "Mã lượt|Occurrence ID|任务实例", "Id"); Col(grid, "Ngày làm việc|Working date|工作日", "Date"); Col(grid, "Công việc|Task|任务", "Name"); Col(grid, "Ghi chú|Note|备注", "Note");
        grid.ItemsSource = selected.Select(r => new { r.Slot.Id, r.Slot.Date, Name = JobName(r.Slot.Job), Note = r.Slot.Submission?.Note }).ToList();
        grid.MouseDoubleClick += async (_, _) => { if (grid.SelectedItem?.GetType().GetProperty("Id")?.GetValue(grid.SelectedItem) is string id) await Inspect(selected.Single(r => r.Slot.Id == id).Slot); };
        f.Fields.Children.Add(grid);
        f.Fields.Children.Add(Btn("Xuất dữ liệu|Export records|导出数据", () =>
        {
            var dialog = new SaveFileDialog { Filter = "Excel|*.xlsx|CSV|*.csv", FileName = "GTM-records.xlsx" };
            if (dialog.ShowDialog(f.Window) == true)
            {
                if(Path.GetExtension(dialog.FileName).Equals(".xlsx",StringComparison.OrdinalIgnoreCase)){AnalysisExport.WriteXlsx(dialog.FileName,selected);return Task.CompletedTask;}
                string Q(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
                File.WriteAllLines(dialog.FileName, new[] { "OccurrenceId,TaskId,WorkingDate,Shift,Assignee,Performer,FirstSubmittedUtc,Outcome,Note" }.Concat(selected.Select(r => string.Join(",", new[] { r.Slot.Id, r.Slot.Job.Id, r.Slot.Date.ToString("yyyy-MM-dd"), r.Slot.Shift, r.Slot.Job.Owner, r.Slot.Submission?.Performer, r.FirstSubmit?.ToUniversalTime().ToString("O"), r.Slot.Submission?.Outcome, r.Slot.Submission?.Note }.Select(Q)))), new System.Text.UTF8Encoding(true));
            }
            return Task.CompletedTask;
        }));
        await f.ShowSave(() => Task.CompletedTask, "Đóng|Close|关闭");
    }
}
