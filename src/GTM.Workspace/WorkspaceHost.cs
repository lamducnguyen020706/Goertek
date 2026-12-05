using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ptcc;

namespace Gtm.Workspace;

public sealed class WorkspaceHost : IAsyncDisposable
{
    readonly Station station;
    readonly SemaphoreSlim gate;
    readonly WebApplication app;
    readonly CancellationTokenSource stop = new();
    readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    readonly Action<bool>? alarm;
    readonly Action? tools, exit;
    readonly Action<string, bool>? windowsOption;
    readonly SimulatedBeacon beacon = new();
    Task? worker;
    List<Slot> slots = [];
    byte[] snapshot = [];
    long version;
    string schedulerError = "";
    DateTime lastWrite;
    DateTimeOffset retry, lampTestUntil;
    DateOnly checkpoint;
    DateTime? rollover;
    public CancellationToken Stopping => app.Lifetime.ApplicationStopping;
    public string Address => app.Urls.Single();
    public string LaunchUrl => Address + "/#" + token;
    public WorkspaceHost(Station station, SemaphoreSlim gate, Action<bool>? alarm = null, Action? tools = null, Action? exit = null, Action<string, bool>? windowsOption = null)
    {
        this.station = station; this.gate = gate; this.alarm = alarm; this.windowsOption = windowsOption; this.tools = tools; this.exit = exit;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o => { o.Listen(IPAddress.Loopback, 0); o.Limits.MaxRequestBodySize = 128L * 1024 * 1024; });
        app = builder.Build();
        app.Use(async (ctx, next) =>
        {
            var req = ctx.Request;
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
            ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; object-src 'none'; base-uri 'none'; form-action 'none'";
            if (req.Host.Value != new Uri(Address).Authority ||
                req.Headers.TryGetValue("Origin", out var origin) && origin != Address ||
                req.Path.StartsWithSegments("/api") && req.Headers["X-GTM-Session"] != token)
            { ctx.Response.StatusCode = 403; return; }
            try { await next(); }
            catch (Exception e) when (!ctx.Response.HasStarted)
            {
                ctx.Response.StatusCode = e is UnauthorizedAccessException ? 403 : 400;
                string code = e is ArgumentException or InvalidOperationException or UnauthorizedAccessException ? e.Message : "storage";
                await ctx.Response.WriteAsJsonAsync(new { error = code.Length < 64 ? code : "storage" });
            }
        });
        foreach (var (path, resource, type) in new[] { ("/", "index.html", "text/html"), ("/app.js", "app.js", "text/javascript"), ("/locale.js", "locale.js", "text/javascript"), ("/app.css", "app.css", "text/css") })
            app.MapGet(path, () => Results.Stream(typeof(WorkspaceHost).Assembly.GetManifestResourceStream("GTM.Workspace.Web." + resource)!, type + "; charset=utf-8"));
        app.MapGet("/api/state", async Task<IResult> (HttpContext ctx) => await Locked(() =>
        {
            ctx.Response.Headers["X-GTM-Version"] = version.ToString();
            ctx.Response.Headers["X-GTM-Time"] = station.Now.ToUnixTimeMilliseconds().ToString();
            ctx.Response.Headers["X-GTM-Lamp"] = beacon.On ? "on" : "off";
            ctx.Response.Headers["X-GTM-Health"] = schedulerError == "" ? "ok" : "error";
            return ctx.Request.Query["version"] == version.ToString() ? Results.NoContent() : Results.Bytes(snapshot, "application/json");
        }));
        app.MapPost("/api/action", async (Command command) => await Locked(() => Action(command)));
        app.MapPost("/api/submit", Submit);
        app.MapGet("/api/file/{id}/{revision:int}/{index:int}", async (string id, int revision, int index) => await Locked(() =>
        {
            var report = station.Revisions(id).Single(r => r.Revision == revision);
            var file = report.Attachments[index];
            return Results.File(Path.GetFullPath(Path.Combine(station.Root, file.Path)), "application/octet-stream", file.Name);
        }));
        app.MapGet("/api/legacy", async () => await Locked(station.Legacy));
        app.MapGet("/api/job-history/{id}", async (string id) => await Locked(() => station.TaskHistory(id)));
        app.MapPost("/api/export", async (string[] ids) => await Locked(() =>
        {
            var selected = ids.ToHashSet();
            var first = station.FirstSubmissions();
            var rows = slots.Where(s => selected.Contains(s.Id)).Select(s =>
                new AnalysisRow(s, first.TryGetValue(s.Id, out var date) ? date : null, s.FirstAcknowledged)).ToList();
            using var file = new MemoryStream();
            AnalysisExport.WriteXlsx(file, rows);
            return Results.Bytes(file.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "GTM.xlsx");
        }));
        app.MapGet("/api/detail/{id}", async (string id) => await Locked(() => station.Revisions(id)));
        app.MapGet("/api/workbook", async () => await Locked(() => Results.Bytes(File.ReadAllBytes(station.WorkbookPath), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Path.GetFileName(station.WorkbookPath))));
        app.MapGet("/api/sample", () => station.IsDemo ? Results.File(Path.Combine(station.Root, "samples", "DEMO-report.txt"), "text/plain", "DEMO-report.txt") : Results.NotFound());
    }
    public async Task Start()
    {
        await Locked(() => { Tick(true); return true; });
        await app.StartAsync(); worker = Schedule();
    }
    public void Open(bool settings = false) => Process.Start(new ProcessStartInfo(settings ? Address + "/?page=settings#" + token : LaunchUrl) { UseShellExecute = true });
    async Task<T> Locked<T>(Func<T> work)
    {
        await gate.WaitAsync();
        try { return work(); } finally { gate.Release(); }
    }
    async Task Schedule()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stop.Token))
                await Locked(() =>
                {
                    try { Tick(false); schedulerError = ""; }
                    catch (Exception e) { if (schedulerError != e.Message) station.Diagnostic("scheduler", e.Message); schedulerError = e.Message; }
                    return true;
                });
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }
    void Tick(bool force)
    {
        var today = DateOnly.FromDateTime(station.LocalNow);
        var stamp = File.GetLastWriteTimeUtc(station.WorkbookPath);
        if (force || checkpoint != today || station.LocalNow >= rollover || stamp != lastWrite || station.Pending > 0 && station.Now >= retry || station.SyncMessage != "" && station.Now >= retry)
        {
            station.Tick(); station.Sync(); station.Tick();
            lastWrite = File.GetLastWriteTimeUtc(station.WorkbookPath); checkpoint = today;
            rollover = null;
            if (today.Day == 1 && station.RegisterCutoff(today) is var boundary && boundary > station.LocalNow)
                rollover = boundary;
            retry = station.Now.AddSeconds(station.SyncMessage == "" ? 1 : 12);
            Refresh();
        }
        var active = slots.Any(s => s.Attention(station.Now));
        beacon.DemandAsync(active || station.Now < lampTestUntil, default).GetAwaiter().GetResult();
        alarm?.Invoke(active && soundEnabled);
    }
    bool soundEnabled;
    static long Epoch(DateTime local) => Calendar.Instant(local).ToUnixTimeMilliseconds();
    void Refresh()
    {
        slots = station.Slots(DateOnly.MinValue, DateOnly.MaxValue);
        var first = station.FirstSubmissions();
        var pending = station.QueuedSlots();
        var prefs = new[] { "locale", "theme", "audio", "usb", "advance", "density", "size", "awake", "startup", "idle", "retention", "attachmentRoot" }.ToDictionary(k => k, k => station.Get(k));
        beacon.Connect(prefs["usb"] == "SIM"); soundEnabled = prefs["audio"] != "OFF";
        var data = new
        {
            jobs = station.Jobs(),
            people = station.Employees(),
            plans = station.Plans(),
            prefs,
            hasPin = station.HasPin,
            demo = station.IsDemo,
            nativeTools = tools != null,
            windowsPower = windowsOption != null,
            workbook = station.WorkbookPath,
            lastSync = station.Get("lastSync"),
            store = Path.Combine(station.Root, station.Get("attachmentRoot", "attachments")),
            pending = station.Pending,
            syncError = station.SyncMessage,
            pendingTasks = station.PendingEdits(),
            simulated = beacon.Connected,
            paused = station.Get("demoPause") == "1",
            occurrences = slots.Select(s => new
            {
                s.Id,
                task = s.Job.Id,
                name = s.Job.Name,
                en = s.Job.English,
                zh = s.Job.Chinese,
                output = s.Job.Output,
                enOutput = s.Job.EnglishOutput,
                zhOutput = s.Job.ChineseOutput,
                s.Job.Owner,
                s.Job.Department,
                s.Job.Cycle,
                files = s.Job.Files == "YES",
                s.Job.Extensions,
                s.Date,
                s.Shift,
                at = Epoch(s.Scheduled),
                due = s.Deadline is { } d ? (long?)Epoch(d) : null,
                finished = first.TryGetValue(s.Id, out var t) ? (long?)t.ToUnixTimeMilliseconds() : null,
                performer = s.Submission?.Performer,
                note = s.Submission?.Note,
                attachmentCount = s.Submission?.Attachments.Count ?? 0,
                outcome = s.Submission?.Outcome,
                pending = pending.Contains(s.Id)
            })
        };
        snapshot = JsonSerializer.SerializeToUtf8Bytes(data, JsonSerializerOptions.Web); version++;
    }
    public async Task Invalidate() => await Locked(() => { Tick(true); return true; });
    public sealed record Command(string Kind, string? Value = null, string? Key = null, Job? Job = null, Job? Original = null, Employee? Employee = null, Plan? Plan = null);
    object Action(Command c)
    {
        string value = c.Value ?? "";
        switch (c.Kind)
        {
            case "unlock": if (station.HasPin) station.Unlock(value); else station.Pin(value); Refresh(); return new { admin = true };
            case "lock": station.Lock(); break;
            case "job": station.Propose(c.Job ?? throw new ArgumentException("name"), c.Original); break;
            case "employee": station.Employee(c.Employee ?? throw new ArgumentException("employee")); break;
            case "plan": station.AddPlan(c.Plan ?? throw new ArgumentException("plan")); break;
            case "option":
                if (c.Key is "awake" or "startup")
                {
                    station.Guard();
                    if (windowsOption == null || c.Key == "startup" && station.IsDemo || value is not ("ON" or "OFF"))
                        throw new ArgumentException("option");
                    windowsOption(c.Key, value == "ON");
                }
                station.Option(c.Key ?? "", value); Refresh(); return new { admin = station.Admin };
            case "pin": station.Pin(value); break;
            case "attachment-root": station.AttachmentRoot(value); break;
            case "cancel-edit": station.CancelEdit(value); break;
            case "archive": station.Archive(c.Original ?? throw new ArgumentException("conflict")); break;
            case "retention":
                if (!int.TryParse(value, out int days)) throw new ArgumentException("time");
                station.Retention(days); break;
            case "restore":
                if (!File.Exists(value) || !Directory.Exists(c.Key)) throw new ArgumentException("path");
                return new { path = station.RestoreCopy(value, c.Key) };
            case "workbook":
                if (station.IsDemo) throw new ArgumentException("demo");
                station.ChooseWorkbook(value); break;
            case "backup": return new { path = station.Backup() };
            case "demo-alert": station.CreateDemoAlerts(1, value == "2" ? 2 : 1); break;
            case "demo-pause": station.PauseDemoWriter(value == "1"); break;
            case "demo-reset":
                if (!station.IsDemo) throw new ArgumentException("demo");
                File.WriteAllText(Path.Combine(station.Root, "reset.request"), "reset"); break;
            case "tools": tools?.Invoke(); return new { };
            case "quit": exit?.Invoke(); return new { };
            case "test-lamp":
                if (!beacon.Connected) throw new InvalidOperationException("device");
                lampTestUntil = station.Now.AddSeconds(4);
                return new { };
            case "test-sound": alarm?.Invoke(true); return new { };
            case "range":
                if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", out var anchor)) throw new ArgumentException("time");
                var start = new DateOnly(anchor.Year, 1 + 3 * ((anchor.Month - 1) / 3), 1);
                var today = DateOnly.FromDateTime(station.LocalNow);
                if (start.AddMonths(3).AddDays(6) >= today) station.Generate(start < today ? today : start, start.AddMonths(3).AddDays(6)); break;
            case "sync": break;
            default: throw new ArgumentException("option");
        }
        Tick(true); return new { pending = station.Pending, admin = station.Admin };
    }
    async Task<IResult> Submit(HttpRequest request)
    {
        var form = await request.ReadFormAsync();
        string id = form["id"].ToString(), attempt = form["attempt"].ToString(), performer = form["performer"].ToString();
        if (!Guid.TryParse(attempt, out _)) throw new ArgumentException("conflict");
        var staging = Directory.CreateTempSubdirectory("GTM-incoming-");
        try
        {
            var paths = new List<string>();
            foreach (var upload in form.Files)
            {
                string name = Path.GetFileName(upload.FileName.Replace('\\', '/'));
                if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException("files");
                string folder = Directory.CreateDirectory(Path.Combine(staging.FullName, paths.Count.ToString())).FullName;
                string path = Path.Combine(folder, name);
                await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) await upload.CopyToAsync(stream);
                paths.Add(path);
            }
            return await Locked(() =>
            {
                station.Submit(id, attempt, form["outcome"] == "NO_DATA" ? "NO_DATA" : "COMPLETED", performer, performer, form["note"].ToString(), paths, form["reason"].ToString());
                Refresh(); retry = DateTimeOffset.MinValue;
                return Results.Ok(new { completed = true, pending = station.Waiting(id) });
            });
        }
        finally { staging.Delete(true); }
    }
    public async ValueTask DisposeAsync()
    {
        stop.Cancel(); if (worker != null) await worker;
        await app.StopAsync(); await app.DisposeAsync(); stop.Dispose();
    }
}
