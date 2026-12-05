using Calendar = Ptcc.Calendar;
using Ptcc;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Globalization;

var root = Path.Combine(Path.GetTempPath(), "GTM thử 中文 " + Guid.NewGuid().ToString("N"));
var repo = Path.GetFullPath(args.FirstOrDefault() ?? ".");
var checks = 0;
void Check(bool result, string name) { if (!result) throw new Exception(name); Console.WriteLine("PASS " + name); checks++; }
void Reject(Action f, string name) { try { f(); } catch { Check(true, name); return; } throw new Exception("Should reject " + name); }
var march = new DateOnly(2026, 3, 31);
var clock = new Clock { At = Calendar.Instant(new(2026, 3, 31, 20, 0, 0)) };
foreach (var start in new[] { new TimeOnly(7, 0), new TimeOnly(7, 30), new TimeOnly(8, 0) })
{
    var plan = new Plan(march, start, start.AddHours(12));
    Check(plan.Resolve(march, "NIGHT", new(2, 0)) == new DateTime(2026, 4, 1, 2, 0, 0), "overnight " + start);
    Check(plan.Window(march, "NIGHT").End == plan.Window(march.AddDays(1), "DAY").Start, "boundary " + start);
    Reject(() => plan.Resolve(march, "DAY", plan.Night), "exclusive end " + start);
}
Check(Calendar.Monday(new(2026, 12, 1)) == new DateOnly(2026, 11, 30) && Calendar.Monday(new(2026, 12, 31)) == new DateOnly(2026, 12, 28), "December weeks");
Check(Calendar.Matches("W", "MON,THU", new(2026, 12, 3)) && !Calendar.Matches("D", "MON,THU", new(2026, 12, 2)), "weekday sets");
Check(Calendar.Matches("M", "LAST_DAY", new(2024, 2, 29)) && Calendar.Matches("M", "LAST_DAY", new(2025, 2, 28)) && !Calendar.Matches("M", "DAY=31", new(2026, 4, 30)), "month ends");
Check(Calendar.Matches("M", "DAY=1,10,20", new(2026, 2, 20)) && Calendar.Matches("Q", "MONTH=3;DAY=31", march) && Calendar.Matches("ONCE", "DATE=2026-03-31", march), "monthly quarterly once");
Reject(() => Calendar.Matches("D", "MON,MON", march), "repeated weekday");
Directory.CreateDirectory(Path.Combine(root, "data")); var path = Path.Combine(root, "data", "GTM_MASTER.xlsx"); File.Copy(Path.Combine(repo, "assets", "PTCC_MASTER.xlsx"), path);
var pin = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
string id, backup; var a = "DEMO01"; var b = "DEMO02"; var attempt = Guid.NewGuid().ToString(); var attachment = Path.Combine(root, "báo cáo 中文.txt"); File.WriteAllText(attachment, "Họ tên\tNgày");
using (var s = new Station(root, clock))
{
    Check(s.Sync(), "open register: " + s.SyncMessage);
    Check(s.Jobs().Count == 5 && s.Jobs().All(j => j.Active == "NO") && !s.Slots(march, march).Any(), "five inactive reference tasks");
    Reject(() => s.Employee(new(a, a, true)), "PIN gate");
    s.Pin(pin); s.Employee(new(a, "Một", true)); s.Employee(new(b, "Hai", true)); s.AddPlan(new(march, new(8, 0), new(20, 0)));
    var j = new Job("DEMO-1", "Kiểm tra", Owner: a, Cycle: "D", Rule: "TUE,WED", Time: "02:00", Files: "YES", Extensions: "TXT", Active: "YES", Shifts: "NIGHT", Reminder: "1");
    s.Propose(j, null); s.Propose(j with { Id = "DEMO-2", Files = "NO" }, null);
    Check(s.Sync(), "publish task versions: " + s.SyncMessage);
    s.Generate(march, march.AddDays(1)); s.Generate(march, march.AddDays(1));
    clock.At = Calendar.Instant(new(2026, 4, 1, 2, 15, 0)); var slots = s.Slots(march, march); Check(slots.Count == 2 && slots.All(x => x.Attention(s.Now)), "two independent alerts and idempotent generation");
    id = slots[0].Id; s.Acknowledge(id, a); Check(s.Slot(id).Attention(s.Now) && s.Slot(slots[1].Id).Attention(s.Now), "legacy acknowledgement cannot suppress an unresolved alert");
    clock.At = clock.At.AddMinutes(1); Check(s.Slot(id).Attention(s.Now), "reminder same occurrence");
    Reject(() => s.Submit(id, attempt, "NO_DATA", a, a, "", []), "NO_DATA note required");
    Reject(() => s.Submit(id, attempt, "NO_DATA", a, a, "Không phát sinh", []), "NO_DATA attachment required");

    Reject(() => s.Submit(id, attempt, "COMPLETED", a, a, "", [path]), "reject extension");
    using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
    {
        s.Submit(id, attempt, "NO_DATA", b, a, "Nghỉ phép, thực hiện thay", [attachment]);
        s.Submit(id, attempt, "NO_DATA", b, a, "Nghỉ phép, thực hiện thay", [attachment]);
        Check(!s.Sync() && s.Waiting(id) && s.Revisions(id).Count == 1, "locked Excel durable single submission");
    }
    Check(!s.Slot(id).Attention(s.Now) && s.Slot(slots[1].Id).Attention(s.Now), "submission resolves only one concurrent alert");
    s.Submit(slots[1].Id, "direct", "COMPLETED", b, b, "", []);
    Check(!s.Slot(slots[1].Id).Attention(s.Now) && s.Slot(slots[1].Id).Job.Owner == a, "direct submission with a substitute, no acknowledgement, note or file");
}
using (var s = new Station(root, clock))
{
    Check(s.Sync() && s.Pending == 0, "replay outbox after restart: " + s.SyncMessage);
    var report = s.Slot(id).Submission!; Check(report.Attachments.Single().Size == new FileInfo(attachment).Length && File.Exists(Path.Combine(root, report.Attachments[0].Path)), "managed relative attachment");
    using (var book = SpreadsheetDocument.Open(path, false))
    {
        foreach (var part in book.WorkbookPart!.WorksheetParts.Where(p => p.TableDefinitionParts.Any(t => t.Table!.Name != "tblTasks")))
        {
            var row = part.Worksheet!.Descendants<Row>().Single(r => r.Elements<Cell>().Any(c => c.InnerText == id));
            var vals = row.Elements<Cell>().Select(c => c.InnerText).ToList();
            Check(vals.Contains("✓") && vals.Contains("NO_DATA") && vals.Contains(b) && vals.Contains(report.Note), "register outcome/identity/note");
        }
    }
    s.Unlock(pin); var job = s.Jobs().Single(j => j.Id == "DEMO-1"); s.Propose(job with { Owner = b }, job); Check(s.Sync(), "edit task"); s.Generate(march, march.AddDays(1)); Check(s.Slot(id).Job.Owner == a, "snapshot after reassignment");
    s.Submit(id, Guid.NewGuid().ToString(), "COMPLETED", a, a, "Đã kiểm tra", [attachment], "Sửa kết quả"); Check(s.Revisions(id).Count == 2, "correction keeps prior files");
    backup = s.Backup(); var restored = s.RestoreCopy(backup, Path.GetDirectoryName(root)!);
    using (var copy = new Station(restored, clock)) Check(copy.Waiting(id) && copy.Revisions(id).Count == 2 && File.Exists(Path.Combine(restored, report.Attachments[0].Path)), "backup queued work and restore to another path");
    clock.At = Calendar.Instant(new(2026, 4, 1, 8, 0, 0)); Check(s.Sync(), "month and quarter rollover");
    using var rolled = SpreadsheetDocument.Open(path, false);
    Check(rolled.WorkbookPart!.WorksheetParts.Count(p => p.Worksheet!.Descendants<Cell>().Any(c => c.CellReference == "B1" && c.InnerText == new DateTime(2026, 4, 1).ToOADate().ToString(CultureInfo.InvariantCulture))) == 2, "April/Q2 period metadata at cutoff");
}
var stage = Path.Combine(root, "attachments", ".stage-interrupted");
Directory.CreateDirectory(stage); File.WriteAllText(Path.Combine(stage, "file.txt"), "preserve");
var orphan = Path.Combine(root, "attachments", "DEMO-1", "2026-03-31", "NIGHT", id, "v99"); Directory.CreateDirectory(orphan);
File.WriteAllText(Path.Combine(orphan, "orphan.txt"), "preserve");
using (var s = new Station(root, clock))
{
    Check(Directory.GetFiles(Path.Combine(root, "recovery"), "*", SearchOption.AllDirectories).Length == 2 && s.Revisions(id).Count == 2, "recover partial and uncommitted final directories");
    s.ImportProvenance(Path.Combine(repo, "demo/migrated/provenance.json")); s.ImportProvenance(Path.Combine(repo, "demo/migrated/provenance.json"));
    Check(s.Legacy().Count == 168, "import all demo provenance markers once");
    s.Unlock(pin); var archived = s.Jobs().Single(j => j.Id == "DEMO-2"); s.Archive(archived); Check(s.Sync(), "archive through workbook");
    Reject(() => s.Propose(archived, null), "tombstone prevents reuse");
    var edit = s.Jobs().Single(j => j.Id == "DEMO-1");
    s.Propose(edit with { Note = "new" }, edit); s.CancelEdit(edit.Id); Check(s.PendingEdits().Count == 0, "cancel staged edit");
    s.Lock(); Reject(() => s.Option("audio", "OFF"), "expiring admin boundary");
    clock.At = clock.At.AddDays(9); s.Tick(); var before = s.Slots(march, march.AddDays(12)).Select(slot => slot.Id).ToList();
    s.Tick(); Check(before.SequenceEqual(s.Slots(march, march.AddDays(12)).Select(slot => slot.Id)), "multi-day clock advance and reconciliation");
}
var transitionPlans = new List<Plan> { new(march.AddDays(-30), new(8, 0), new(20, 0)), new(march.AddDays(1), new(7, 30), new(19, 30)) };
Check(ShiftCalendar.Window(transitionPlans, march, "NIGHT").End == ShiftCalendar.Window(transitionPlans, march.AddDays(1), "DAY").Start, "shift plan transition without gap");
void Inject(string sql)
{
    using var c = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "data", "PTCC.sqlite"), Pooling = false }.ToString()); c.Open();
    using var cmd = c.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery();
}
using (var s = new Station(root, clock))
{
    s.Unlock(pin);
    int revisions = s.Revisions(id).Count;
    Inject("CREATE TRIGGER fail_commit BEFORE INSERT ON reports BEGIN SELECT RAISE(ABORT,'test failure'); END;");
    Reject(() => s.Submit(id, Guid.NewGuid().ToString(), "COMPLETED", a, a, "Kiểm thử", [attachment], "test"), "abort transaction after file finalization");
    Check(s.Revisions(id).Count == revisions && !Directory.Exists(Path.Combine(root, "attachments", "DEMO-1", "2026-03-31", "NIGHT", id, "v3")), "aborted revision remains recoverable and uncommitted");
    Inject("DROP TRIGGER fail_commit");
    s.Submit(id, Guid.NewGuid().ToString(), "COMPLETED", a, a, "Kiểm thử", [attachment], "test");
    Inject("CREATE TRIGGER fail_ack BEFORE DELETE ON outbox BEGIN SELECT RAISE(ABORT,'test failure'); END;");
    Check(!s.Sync() && s.Waiting(id), "fail outbox acknowledgement after replacement");
    Inject("DROP TRIGGER fail_ack"); Check(s.Sync() && !s.Waiting(id) && s.Revisions(id).Count == revisions + 1, "safe workbook replay after partial success");
    s.AttachmentRoot("attachments/Line1"); Reject(() => s.AttachmentRoot("../outside"), "prevent attachment escape");
    s.Submit(id, Guid.NewGuid().ToString(), "COMPLETED", a, a, "Chuyển nơi lưu", [attachment], "test");
    Check(s.Revisions(id)[0].Attachments[0].Path.Contains("Line1") && s.Sync(), "alternate relative store");
}
using (var s = new Station(root, clock))
{
    var job = s.Jobs().Single(j => j.Id == "TSK-0003");
    s.Unlock(pin); s.Propose(job with { Note = "quản lý sửa" }, job);
    using (var external = SpreadsheetDocument.Open(path, true))
    {
        var sheet = external.WorkbookPart!.WorksheetParts.Single(p => p.TableDefinitionParts.Any(t => t.Table!.Name == "tblTasks")).Worksheet!;
        var row = sheet.Descendants<Row>().Single(r => r.Elements<Cell>().Any(c => c.InnerText == job.Id));
        var target = row.Elements<Cell>().Single(c => c.CellReference!.Value!.StartsWith("B"));
        target.RemoveAllChildren(); target.DataType = CellValues.InlineString; target.InlineString = new InlineString(new Text("Tên Excel bên ngoài"));
        sheet.Save();
    }
    Check(!s.Sync() && s.PendingEdits().Contains(job.Id), "concurrent external task edit blocks stale manager change");
    s.CancelEdit(job.Id); Check(s.Sync() && s.Jobs().Single(j => j.Id == job.Id).Name == "Tên Excel bên ngoài", "reload external edit without overwrite");
    using var package = SpreadsheetDocument.Open(path, false);
    Check(package.WorkbookPart!.WorksheetParts.All(p => p.Worksheet!.SheetViews != null && p.TableDefinitionParts.Single().Table!.AutoFilter != null), "preserve freeze views and filters");
    Check(package.WorkbookPart.WorksheetParts.Count(p => p.WorksheetCommentsPart != null) == 2 && package.WorkbookPart.WorksheetParts.Any(p => p.Worksheet!.Descendants<DataValidation>().Any()), "preserve comments and native validations");
}
using (var s = new Station(root, clock))
{
    var future = s.Slots(march, march.AddMonths(3)).First(r => r.Submission == null && r.Scheduled <= s.LocalNow);
    s.Acknowledge(future.Id);
    Check(s.Slot(future.Id).Ack == "" && s.Slot(future.Id).AckMethod == "STATION", "station acknowledgement has no fabricated employee");
    var rows = s.Analysis(march, march.AddMonths(3)); var m = Analytics.Calculate(rows, s.Now).ToDictionary(v => v.Code);
    Check(m["completion"].Numerator + m["pending"].Numerator == m["started"].Numerator, "analytics completion denominator reconciles");
    Check(m["planned"].Numerator == rows.Count && m["submitted"].Records.Distinct().Count() == m["submitted"].Numerator, "analytical cohort counts occurrences once");
    Check(Analytics.Calculate([], s.Now).First().Percent == null, "empty cohort has unavailable percentage");
    var corrected = rows.Single(r => r.Slot.Id == id); Check(corrected.FirstSubmit == s.Revisions(id).Min(r => r.Submitted), "analytics retains first submission timestamp");
}
var productionFingerprint=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"data","PTCC.sqlite"))));
var demoRoot = root + "-demo"; Directory.CreateDirectory(Path.Combine(demoRoot, "data")); File.Copy(Path.Combine(repo, "assets/PTCC_MASTER.xlsx"), Path.Combine(demoRoot, "data/GTM_MASTER.xlsx"));
var demoClock = new DemoClock();
using (var demo = new Station(demoRoot, demoClock))
{
    demo.EnableDemo(); demo.InitializeDemo(demoClock);
    demo.Unlock("246810");
    Reject(() => demo.ChooseWorkbook(path), "demo cannot switch to production workbook");
    demo.Lock();
    Check(demo.Jobs().Count(j => j.Id.StartsWith("DEMO")) >= 13, "demo configured tasks");
    var slots = demo.Slots(DateOnly.MinValue, DateOnly.MaxValue);
    Check(slots.Count(s => s.Submission != null) > 100 && slots.Any(s => s.Scheduled > demo.LocalNow), "demo history and upcoming work");
    Check(slots.All(s => s.Submission == null || s.Submission.Submitted <= demo.Now), "demo has no completion in the future");
    var count = slots.Count; demo.InitializeDemo(demoClock); Check(count == demo.Slots(DateOnly.MinValue, DateOnly.MaxValue).Count, "demo initialization idempotent");
    demo.PauseDemoWriter(true); Check(!demo.Sync(), "demo writer pause"); demo.PauseDemoWriter(false); Check(demo.Sync(), "demo writer resumes");
    Check(slots.Where(s => s.Submission != null).SelectMany(s => s.Submission!.Attachments).All(f => File.Exists(Path.Combine(demoRoot, f.Path))), "demo historical attachments exist");
}
Check(productionFingerprint==Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"data","PTCC.sqlite")))),"production database unaffected by demo");
var movedDemo=demoRoot+" moved 中文";Directory.Move(demoRoot,movedDemo);
using(var moved=new Station(movedDemo,demoClock)){
    moved.EnableDemo();moved.InitializeDemo(demoClock);
    Check(moved.Slots(DateOnly.MinValue,DateOnly.MaxValue).Where(s=>s.Submission!=null).SelectMany(s=>s.Submission!.Attachments).All(f=>File.Exists(Path.Combine(movedDemo,f.Path))),"demo move and restart keeps referenced files");
}
var beacon = new SimulatedBeacon(); beacon.Connect(true); await beacon.DemandAsync(true, default); Check(beacon.On, "simulated demand"); beacon.Connect(false); Check(!beacon.On, "disconnect clears demand");
AnalyticalChecks.Run(Check);
Console.WriteLine($"{checks} checks completed.");
if (args.Contains("--soak")) Soak.Run(root, clock, march);
sealed class Clock : TimeProvider { public DateTimeOffset At; public override DateTimeOffset GetUtcNow() => At; }
