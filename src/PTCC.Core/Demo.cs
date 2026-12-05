namespace Ptcc;

public sealed class DemoClock : TimeProvider
{
    public TimeSpan Offset { get; set; }
    public DateTimeOffset? Simulated { get; set; }
    public override DateTimeOffset GetUtcNow() => Simulated ?? DateTimeOffset.UtcNow.Add(Offset);
}
public sealed partial class Station
{
    public bool IsDemo { get; private set; }
    public void EnableDemo() { IsDemo = true; }
    public void PauseDemoWriter(bool paused) { if (!IsDemo) throw new InvalidOperationException("demo"); Set("demoPause", paused ? "1" : "0"); }
    public void InitializeDemo(DemoClock clock)
    {
        if (!IsDemo) throw new InvalidOperationException("demo");
        if (Get("demoInitialized") == "1") return;
        var real = clock.GetUtcNow(); var date = DateOnly.FromDateTime(Calendar.Local(real)).AddDays(-21);
        clock.Simulated = Calendar.Instant(date.ToDateTime(new TimeOnly(0, 0)));
        try
        {
            Pin("246810");
            Option("usb", "SIM");
            Employee(new("DEMO01", "Nguyễn An", true)); Employee(new("DEMO02", "陈明", true)); Employee(new("DEMO03", "Lê Bình", true));
            AddPlan(new(date, new(8, 0), new(20, 0)));
            if (!Sync()) throw new IOException(SyncMessage);
            string[] names = ["Kiểm tra bàn giao", "Xác nhận chất lượng", "Kiểm tra vật tư", "Kiểm tra an toàn", "Kiểm tra thiết bị", "Báo cáo nhân lực", "Rà soát nhãn", "Kiểm kê cuối tháng", "Xác nhận ca đêm", "Báo cáo hàng tuần", "Kiểm tra theo quý", "Theo dõi bất thường"];
            for (int i = 0; i < 12; i++)
            {
                string cycle = i == 7 ? "M" : i == 9 ? "W" : i == 10 ? "Q" : "D";
                string rule = cycle switch { "M" => "LAST_DAY", "W" => "MON,THU", "Q" => "MONTH=3;DAY=15", _ => "MON,TUE,WED,THU,FRI,SAT,SUN" };
                var j = new Job($"DEMO-{i + 1:000}", names[i], Department: "DEMO · Line 1", Owner: i % 3 == 0 ? "DEMO02" : "DEMO01", Cycle: cycle, Rule: rule,
                    Time: i == 8 ? "02:00" : $"{9 + i % 8:00}:00", Due: i % 3 == 0 ? (i == 8 ? "03:00" : $"{10 + i % 8:00}:00") : "", Files: i % 3 == 0 ? "YES" : "NO",
                    Extensions: "TXT,XLSX,PDF", Active: i == 11 ? "NO" : "YES", Shifts: i == 8 ? "NIGHT" : "DAY", Chinese: new[] { "交接班检查", "质量确认", "物料检查", "安全检查", "设备检查", "人力报告", "标签复核", "月末盘点", "夜班确认", "周报", "季度检查", "异常跟踪" }[i], English: "DEMO · " + new[] { "Shift handover", "Quality check", "Material check", "Safety check", "Equipment check", "Staffing report", "Label review", "Month-end stock check", "Night shift verification", "Weekly report", "Quarterly review", "Exception follow-up" }[i], Offset: i % 3 == 0 ? "0" : "");
                var existing = Jobs().FirstOrDefault(x => x.Id == j.Id);
                if (existing == null) Propose(j, null);
            }
            if (!Sync()) throw new IOException(SyncMessage);
            Directory.CreateDirectory(Path.Combine(Root, "samples"));
            var sample = Path.Combine(Root, "samples", "DEMO-report.txt"); File.WriteAllText(sample, "GTM DEMO\nKiểm tra hoàn thành · Checked · 已检查\n");
            Generate(date, date.AddDays(20));
            int count = 0;
            foreach (var s in Slots(date, date.AddDays(20)).OrderBy(s => s.Scheduled))
            {
                count++; if (count % 9 == 0) continue;
                var completedAt = Calendar.Instant(s.Scheduled.AddMinutes(count % 7 == 0 ? 95 : 18));
                if (completedAt > real) continue;
                clock.Simulated = completedAt;
                string performer = count % 8 == 0 ? "DEMO03" : s.Job.Owner;
                Submit(s.Id, "demo-history-" + s.Id, count % 6 == 0 ? "NO_DATA" : "COMPLETED", performer, performer, "DEMO · Dữ liệu thử nghiệm", s.Job.Files == "YES" ? [sample] : []);
            }
            Set("demoInitialized", "1"); Set("checkpoint", Day(date.AddDays(20))); Set("dirty", "1");
        }
        finally { clock.Simulated = null; Lock(); }
        Unlock("246810"); CreateDemoAlerts(2); CreateDemoAlerts(5); Lock(); Tick(); Sync();
    }
    public void CreateDemoAlerts(int minutes, int count = 1)
    {
        if (!IsDemo) throw new InvalidOperationException("demo");
        var at = LocalNow.AddMinutes(minutes); var day = DateOnly.FromDateTime(at); var p = PlanOn(day)!;
        string shift = TimeOnly.FromDateTime(at) >= p.Night || TimeOnly.FromDateTime(at) < p.Day ? "NIGHT" : "DAY";
        if (shift == "NIGHT" && TimeOnly.FromDateTime(at) < p.Day) day = day.AddDays(-1);
        for (int i = 0; i < count; i++)
        {
            var j = new Job("DEMO-LIVE-" + Guid.NewGuid().ToString("N")[..8], "DEMO · Kiểm tra báo động", Owner: "DEMO01", Cycle: "ONCE", Rule: "DATE=" + Day(day),
                Time: at.ToString("HH:mm:ss"), Files: i % 2 == 0 ? "NO" : "YES", Extensions: "TXT,XLSX,PDF", Active: "YES", Shifts: shift, Chinese: "演示 · 警报检查", English: "DEMO · Alarm check");
            // This is an explicit stimulus in an isolated demo workspace.
            var previous = adminUntil; adminUntil = Now.AddMinutes(1);
            try { Propose(j, null); } finally { adminUntil = previous; }
        }
        if (!Sync()) throw new IOException(SyncMessage); Generate(day, day);
    }
}
