using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Ptcc;

public sealed record Employee(string Code, string Name, bool Active);
public sealed record FileItem(string Name, string Path, long Size, string Sha256);
public sealed record Report(int Revision, string Attempt, string Outcome, string Performer, string Submitter, string Note,
    DateTimeOffset Submitted, List<FileItem> Attachments, string Reason);
public sealed record Slot(string Id, DateOnly Date, string Shift, Job Job, Plan Plan, DateTime Start, DateTime End,
    DateTime Scheduled, DateTime? Deadline, string Ack = "", DateTimeOffset? Acknowledged = null, DateTimeOffset? RemindAt = null, Report? Submission = null, string AckMethod = "", DateTimeOffset? FirstAcknowledged = null)
{
    public bool Attention(DateTimeOffset now) => Submission == null && Scheduled <= Calendar.Local(now);
    public bool Late(DateTimeOffset now) => Deadline is { } due && Submission == null && due < Calendar.Local(now);
}
public sealed record Edit(Job? Original, Job Proposed);
public sealed partial class Station : IDisposable
{
    readonly SqliteConnection db;
    public string Root { get; }
    readonly TimeProvider clock;
    public DateTimeOffset Now => clock.GetUtcNow();
    public DateTime LocalNow => Calendar.Local(Now);
    DateTimeOffset adminUntil;
    public bool Admin => Now < adminUntil;
    public bool HasPin => Get("pin") != "";
    public string SyncMessage { get; private set; } = "";
    public Station(string root, TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System; Root = Path.GetFullPath(root);
        foreach (var folder in new[] { "data", "attachments", "backups", "config", "logs", "recovery" }) Directory.CreateDirectory(Path.Combine(Root, folder));
        db = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(Root, "data", "PTCC.sqlite"), Pooling = false }.ToString());
        db.Open();
        Exec("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;");
        var version = Rows("PRAGMA user_version").Single()[0];
        if (version != "0" && version != "1" && version != "2") throw new InvalidDataException("schema");
        Exec("""
        BEGIN IMMEDIATE;
        CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY,v TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS employees(k TEXT PRIMARY KEY,v TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS plans(k TEXT PRIMARY KEY,v TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS jobs(k TEXT PRIMARY KEY,v TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS versions(n INTEGER PRIMARY KEY,kind TEXT,k TEXT,stamp TEXT,v TEXT);
        CREATE TABLE IF NOT EXISTS slots(k TEXT PRIMARY KEY,task TEXT,day TEXT,shift TEXT,v TEXT,UNIQUE(task,day,shift));
        CREATE INDEX IF NOT EXISTS slots_day ON slots(day);
        CREATE TABLE IF NOT EXISTS tombstones(k TEXT PRIMARY KEY,stamp TEXT);
        CREATE TABLE IF NOT EXISTS cancelled(k TEXT PRIMARY KEY,stamp TEXT,v TEXT);
        CREATE TABLE IF NOT EXISTS reports(slot TEXT,revision INTEGER,attempt TEXT UNIQUE,v TEXT,PRIMARY KEY(slot,revision));
        CREATE TABLE IF NOT EXISTS acknowledgements(slot TEXT,stamp TEXT,employee TEXT);
        CREATE TABLE IF NOT EXISTS outbox(k TEXT PRIMARY KEY,kind TEXT,v TEXT);
        CREATE TABLE IF NOT EXISTS outbox_age(k TEXT PRIMARY KEY,stamp TEXT);
        CREATE TRIGGER IF NOT EXISTS forget_outbox_age AFTER DELETE ON outbox BEGIN DELETE FROM outbox_age WHERE k=OLD.k; END;
        PRAGMA user_version=2;
        COMMIT;
        """);
        RecoverFiles();
    }
    static string Json<T>(T v) => JsonSerializer.Serialize(v);
    static T Read<T>(string s) => JsonSerializer.Deserialize<T>(s)!;
    static string Day(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    SqliteCommand Command(string sql, params object?[] args)
    {
        var c = db.CreateCommand(); c.CommandText = sql;
        for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$p" + i, args[i] ?? DBNull.Value);
        return c;
    }
    void Exec(string sql, params object?[] args) { using var c = Command(sql, args); c.ExecuteNonQuery(); }
    List<string[]> Rows(string sql, params object?[] args)
    {
        using var c = Command(sql, args); using var r = c.ExecuteReader(); var result = new List<string[]>();
        while (r.Read()) result.Add(Enumerable.Range(0, r.FieldCount).Select(i => Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? "").ToArray());
        return result;
    }
    void Atomic(Action a) { Exec("BEGIN IMMEDIATE"); try { a(); Exec("COMMIT"); } catch { Exec("ROLLBACK"); throw; } }
    public string Get(string key, string fallback = "") => Rows("SELECT v FROM settings WHERE k=$p0", key).FirstOrDefault()?[0] ?? fallback;
    void Set(string key, string value) => Exec("INSERT OR REPLACE INTO settings VALUES($p0,$p1)", key, value);
    public void Option(string key, string value)
    {
        Guard();
        if (key == "reminder" && (!int.TryParse(value, out var n) || n < 1 || n > 10080)) throw new ArgumentException("reminder");
        if (key is "advance" or "idle" && (!int.TryParse(value, out var minutes) || minutes < 0 || minutes > 1440)) throw new ArgumentException("time");
        if (key is not ("advance" or "reminder" or "theme" or "locale" or "usb" or "audio" or "density" or "size" or "awake" or "startup" or "idle")) throw new ArgumentException("option");
        Set(key, value);
    }
    public void Guard() { if (!Admin) throw new UnauthorizedAccessException("pin"); }
    public void Pin(string pin)
    {
        if (HasPin) Guard();
        if (pin.Length < 6 || pin.Length > 64 || !pin.All(char.IsAsciiDigit)) throw new ArgumentException("pinlength");
        var salt = RandomNumberGenerator.GetBytes(16);
        Set("pin", Convert.ToHexString(salt) + "." + Convert.ToHexString(Hash(pin, salt))); adminUntil = Now.AddMinutes(10);
    }
    static byte[] Hash(string pin, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(pin, salt, 180000, HashAlgorithmName.SHA256, 32);
    public void Unlock(string pin)
    {
        if (Now.ToUnixTimeSeconds() < long.Parse(Get("wait", "0"))) throw new UnauthorizedAccessException("wait");
        var parts = Get("pin").Split('.');
        if (parts.Length != 2 || !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(parts[1]), Hash(pin, Convert.FromHexString(parts[0]))))
        {
            int count = Math.Min(8, int.Parse(Get("fails", "0")) + 1);
            Atomic(() => { Set("fails", count.ToString()); Set("wait", (Now.ToUnixTimeSeconds() + Math.Min(60, 1 << count)).ToString()); });
            throw new UnauthorizedAccessException("pin");
        }
        Set("fails", "0"); adminUntil = Now.AddMinutes(10);
    }
    public void Lock() => adminUntil = default;
    public List<Employee> Employees() => Rows("SELECT v FROM employees ORDER BY k").Select(r => Read<Employee>(r[0])).ToList();
    bool Active(string code) => Rows("SELECT v FROM employees WHERE k=$p0", code).FirstOrDefault() is { } row && Read<Employee>(row[0]).Active;
    public void Employee(Employee e)
    {
        Guard(); if (string.IsNullOrWhiteSpace(e.Code) || string.IsNullOrWhiteSpace(e.Name)) throw new ArgumentException("employee");
        Exec("INSERT OR REPLACE INTO employees VALUES($p0,$p1)", e.Code, Json(e));
    }
    public List<Plan> Plans() => Rows("SELECT v FROM plans ORDER BY k").Select(r => Read<Plan>(r[0])).ToList();
    public Plan? PlanOn(DateOnly d) => Plans().LastOrDefault(p => p.Effective <= d);
    public void AddPlan(Plan p)
    {
        Guard(); _ = p.Window(p.Effective, "DAY");
        var plans = Plans();
        if (plans.Count > 0 && (p.Effective <= DateOnly.FromDateTime(LocalNow) || plans.Any(q => q.Effective == p.Effective))) throw new ArgumentException("effective");
        var proposed = plans.Append(p).OrderBy(x => x.Effective).ToList();
        foreach (var next in proposed.Skip(1))
        {
            var previousDate = next.Effective.AddDays(-1); var previous = proposed.Last(q => q.Effective < next.Effective);
            var cut = ShiftCalendar.Window(proposed, previousDate, "NIGHT");
            if (next == p && previous.Day != p.Day && cut.Start <= LocalNow) throw new ArgumentException("effective");
            foreach (var job in Jobs().Where(j => j.Active == "YES" && j.Shifts.Split(',').Contains("NIGHT") && Calendar.Matches(j.Cycle, j.Rule, previousDate)))
                _ = ShiftCalendar.Resolve(cut.Start, cut.End, previousDate, Calendar.Clock(job.Time));
        }
        foreach (var j in Jobs()) j.Validate(p, Active);
        Atomic(() => { Exec("INSERT INTO plans VALUES($p0,$p1)", Day(p.Effective), Json(p)); Version("plan", Day(p.Effective), Json(p)); Set("dirty", "1"); });
    }
    public List<Job> Jobs() => Rows("SELECT v FROM jobs ORDER BY rowid").Select(r => Read<Job>(r[0])).ToList();
    void Version(string kind, string key, string value) => Exec("INSERT INTO versions(kind,k,stamp,v) VALUES($p0,$p1,$p2,$p3)", kind, key, Now.ToString("O"), value);
    void Queue(string id,string kind,string value){
        Exec("INSERT INTO outbox VALUES($p0,$p1,$p2) ON CONFLICT(k) DO UPDATE SET kind=excluded.kind,v=excluded.v",id,kind,value);
        Exec("INSERT OR IGNORE INTO outbox_age VALUES($p0,$p1)",id,Now.ToString("O"));
    }
    public (int Count,DateTimeOffset? Oldest) OutboxStatus(){
        var age=Rows("SELECT MIN(stamp) FROM outbox_age").Single()[0];
        return(Pending,DateTimeOffset.TryParse(age,out var t)?t:null);
    }
    public int Pending => int.Parse(Rows("SELECT count(*) FROM outbox")[0][0]);
    public void Propose(Job j, Job? original)
    {
        Guard(); if (Plans().Count == 0 && j.Active == "YES") throw new ArgumentException("plan");
        foreach (var p in Plans().DefaultIfEmpty(new(DateOnly.FromDateTime(LocalNow), new(8, 0), new(20, 0)))) j.Validate(p, Active);
        if (Rows("SELECT k FROM tombstones WHERE k=$p0", j.Id).Count != 0 || Jobs().SingleOrDefault(x => x.Id == j.Id) != original || Rows("SELECT k FROM outbox WHERE k=$p0", "task:" + j.Id).Count != 0) throw new InvalidOperationException("conflict");
        Queue("task:"+j.Id,"task",Json(new Edit(original,j)));
    }
    public void Archive(Job job)
    {
        Guard();
        if (Jobs().SingleOrDefault(j => j.Id == job.Id) != job || Rows("SELECT k FROM outbox WHERE k=$p0", "task:" + job.Id).Count != 0) throw new InvalidOperationException("conflict");
        Queue("task:"+job.Id,"archive",Json(job));
    }
    public List<string> PendingEdits() => Rows("SELECT k FROM outbox WHERE kind IN ('task','archive') ORDER BY rowid").Select(row => row[0][5..]).ToList();
    public void CancelEdit(string id) { Guard(); Exec("DELETE FROM outbox WHERE k=$p0 AND kind IN ('task','archive')", "task:" + id); }
    public List<string> TaskHistory(string id) => Rows("SELECT stamp,kind,v FROM versions WHERE k=$p0 AND kind IN ('task','archive') ORDER BY n DESC", id)
        .Select(r => { var j = Read<Job>(r[2]); return $"{Calendar.Local(DateTimeOffset.Parse(r[0])):dd/MM/yyyy HH:mm} · {j.Name} · {j.Owner} · {j.Shifts} · {j.Rule} · {j.Time} · {j.Active}"; }).ToList();
    public List<Slot> Slots(DateOnly from, DateOnly to) => Rows("SELECT v FROM slots WHERE day BETWEEN $p0 AND $p1 ORDER BY day,shift,task", Day(from), Day(to)).Select(r => Read<Slot>(r[0])).ToList();
    public Slot Slot(string id) => Read<Slot>(Rows("SELECT v FROM slots WHERE k=$p0", id).Single()[0]);
    void Save(Slot s)
    {
        Exec("INSERT INTO slots VALUES($p0,$p1,$p2,$p3,$p4) ON CONFLICT(k) DO UPDATE SET v=excluded.v", s.Id, s.Job.Id, Day(s.Date), s.Shift, Json(s));
        Queue(s.Id,"slot","");
    }
    public void Generate(DateOnly from, DateOnly to)
    {
        var plans = Plans(); if (plans.Count == 0) return;
        var jobs = Jobs().Where(j => j.Active == "YES").ToList();
        var activated = new Dictionary<string, DateTime>();
        foreach (var version in Rows("SELECT k,stamp,v FROM versions WHERE kind='task' ORDER BY n"))
        {
            var versionJob = Read<Job>(version[2]);
            if (versionJob.Active == "YES") activated.TryAdd(version[0], Calendar.Local(DateTimeOffset.Parse(version[1])));
            else activated.Remove(version[0]);
        }
        var existing = Slots(from, to).ToDictionary(s => (s.Job.Id, s.Date, s.Shift));
        Atomic(() =>
        {
            for (var date = from; date <= to; date = date.AddDays(1))
            {
                var plan = plans.LastOrDefault(p => p.Effective <= date); if (plan == null) continue;
                foreach (var job in jobs)
                {
                    if (!Calendar.Matches(job.Cycle, job.Rule, date)) continue;
                    foreach (var shift in job.Shifts.Split(','))
                    {
                        existing.Remove((job.Id, date, shift), out var old);
                        var (start, end) = ShiftCalendar.Window(plans, date, shift);
                        if (old != null && (old.Scheduled <= LocalNow || old.Acknowledged != null || old.Submission != null || old.Job == job && old.Plan == plan && old.End == end)) continue;
                        var at = ShiftCalendar.Resolve(start, end, date, Calendar.Clock(job.Time));
                        if (old == null && activated.TryGetValue(job.Id, out var since) && at < since) continue;
                        Save(new(old?.Id ?? Guid.NewGuid().ToString("N"), date, shift, job, plan, start, end, at, job.Deadline(date, at)));
                    }
                }
            }
            foreach (var s in existing.Values.Where(s => s.Scheduled > LocalNow && s.Acknowledged == null && s.Submission == null))
            {
                Exec("INSERT OR REPLACE INTO cancelled VALUES($p0,$p1,$p2)", s.Id, Now.ToString("O"), Json(s));
                Exec("DELETE FROM slots WHERE k=$p0", s.Id); Queue(s.Id,"slot","");
            }
        });
    }
    public void Tick()
    {
        var today = DateOnly.FromDateTime(LocalNow);
        if (Get("checkpoint") == Day(today) && Get("dirty") != "1") return;
        var from = DateOnly.TryParse(Get("checkpoint"), out var last) && last < today ? last.AddDays(-1) : today.AddDays(-1);
        var quarter = new DateOnly(today.Year, 1 + 3 * ((today.Month - 1) / 3), 1);
        Generate(from, quarter.AddMonths(3).AddDays(7));
        Set("checkpoint", Day(today)); Set("dirty", "0");
    }
    public void Acknowledge(string id, string employee = "")
    {
        if (employee != "" && !Active(employee)) throw new ArgumentException("employee");
        var s = Slot(id); if (!s.Attention(Now)) return;
        var now = Now; var minutes = int.Parse(s.Job.Reminder == "" ? Get("reminder", "10") : s.Job.Reminder);
        Atomic(() =>
        {
            Exec("INSERT INTO acknowledgements VALUES($p0,$p1,$p2)", id, now.ToString("O"), employee);
            Save(s with { Ack = employee, AckMethod = employee == "" ? "STATION" : "DECLARED_EMPLOYEE", FirstAcknowledged = s.FirstAcknowledged ?? s.Acknowledged ?? now, Acknowledged = now, RemindAt = now.AddMinutes(minutes) });
        });
    }
    public void Submit(string id, string attempt, string outcome, string performer, string submitter, string note, IReadOnlyList<string> files, string reason = "")
    {
        var s = Slot(id);
        if (Rows("SELECT slot FROM reports WHERE attempt=$p0", attempt).FirstOrDefault() is { } previous)
        {
            if (previous[0] != id) throw new ArgumentException("conflict"); return;
        }
        if (s.Submission != null) { Guard(); if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("reason"); }
        if (s.Scheduled > LocalNow) throw new ArgumentException("future");
        if (!Active(performer) || !Active(submitter)) throw new ArgumentException("employee");
        if (outcome is not ("COMPLETED" or "NO_DATA")) throw new ArgumentException("outcome");
        if (outcome == "NO_DATA" && string.IsNullOrWhiteSpace(note)) throw new ArgumentException("note");
        if (s.Job.Files is not ("YES" or "NO") || s.Job.Files == "YES" && files.Count == 0) throw new ArgumentException("files");
        var revision = 1 + (s.Submission?.Revision ?? 0);
        var attachmentRoot = Get("attachmentRoot", "attachments");
        var relative = Path.Combine(attachmentRoot, s.Job.Id, Day(s.Date), s.Shift, id, "v" + revision);
        var final = Path.Combine(Root, relative); var stage = Path.Combine(Root, attachmentRoot, ".stage-" + Guid.NewGuid().ToString("N"));
        var metadata = new List<FileItem>(); Directory.CreateDirectory(stage);
        try
        {
            foreach (var src in files)
            {
                var name = Path.GetFileName(src); var allowed = s.Job.Extensions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (allowed.Length > 0 && !allowed.Contains(Path.GetExtension(name).TrimStart('.'), StringComparer.OrdinalIgnoreCase)) throw new ArgumentException("extension");
                var stored = $"{metadata.Count + 1:D3}-{string.Join("_", name.Split(Path.GetInvalidFileNameChars()))}";
                var target = Path.Combine(stage, stored);
                using var input = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var output = new FileStream(target, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                input.CopyTo(output); output.Flush(true);
                if (output.Length == 0 || output.Length != input.Length) throw new IOException("empty");
                output.Position = 0; metadata.Add(new(name, Path.Combine(relative, stored), output.Length, Convert.ToHexString(SHA256.HashData(output))));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(final)!); Directory.Move(stage, final);
            var report = new Report(revision, attempt, outcome, performer, submitter, note, Now, metadata, reason);
            Atomic(() => { Exec("INSERT INTO reports VALUES($p0,$p1,$p2,$p3)", id, revision, attempt, Json(report)); Save(s with { Submission = report }); });
        }
        catch { RecoverFiles(); throw; }
    }
    public Dictionary<string, DateTimeOffset> FirstSubmissions() =>
        Rows("SELECT slot,v FROM reports WHERE revision=1").ToDictionary(row => row[0], row => Read<Report>(row[1]).Submitted);
    public List<Report> Revisions(string id) => Rows("SELECT v FROM reports WHERE slot=$p0 ORDER BY revision DESC", id).Select(r => Read<Report>(r[0])).ToList();
    public bool Waiting(string id) => Rows("SELECT k FROM outbox WHERE k=$p0", id).Count > 0;
    public void AttachmentRoot(string relative)
    {
        Guard();
        // Keep all managed file stores beneath the portable attachment directory.
        var baseDir = Path.GetFullPath(Path.Combine(Root, "attachments"));
        var path = Path.GetFullPath(Path.Combine(Root, relative));
        if (path != baseDir && !path.StartsWith(baseDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("files");
        string rel = Path.GetRelativePath(Root, path);
        if (rel != "attachments" && rel.Split(Path.DirectorySeparatorChar).Length != 2) throw new ArgumentException("files");
        if (rel != "attachments" && (Jobs().Any(j => j.Id.Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)) || Path.GetFileName(path).StartsWith(".stage-"))) throw new ArgumentException("files");
        Directory.CreateDirectory(path);
        for (var dir = new DirectoryInfo(path); dir != null && dir.FullName != Root; dir = dir.Parent)
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new ArgumentException("files");
        Atomic(() => { Set("attachmentRoot", rel); Set("fileRoot:" + rel, rel); });
    }
    void RecoverFiles()
    {
        var roots = Rows("SELECT v FROM settings WHERE k LIKE 'fileRoot:%'").Select(r => r[0]).Append("attachments").Distinct();
        foreach (var folder in roots)
        {
            var root = Path.GetFullPath(Path.Combine(Root, folder));
            var baseDir = Path.Combine(Root, "attachments");
            if (root != baseDir && !root.StartsWith(baseDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("files");
            if (!Directory.Exists(root)) continue;
            var orphan = new List<string>(Directory.GetDirectories(root, ".stage-*"));
            foreach (var dir in Directory.EnumerateDirectories(root, "v*", SearchOption.AllDirectories))
            {
                var parts = Path.GetRelativePath(root, dir).Split(Path.DirectorySeparatorChar);
                if (parts.Length == 5 && int.TryParse(parts[4].AsSpan(1), out var rev) && Rows("SELECT slot FROM reports WHERE slot=$p0 AND revision=$p1", parts[3], rev).Count == 0) orphan.Add(dir);
            }
            foreach (var dir in orphan) Directory.Move(dir, Path.Combine(Root, "recovery", Guid.NewGuid().ToString("N") + "-" + Path.GetFileName(dir)));
        }
    }
    public void Dispose() => db.Dispose();
}
