using System.Diagnostics;
using Ptcc;
using Gtm.Workspace;

bool demo = args.Contains("--demo") || File.Exists(Path.Combine(AppContext.BaseDirectory, "GTM.demo"));
string parent = Environment.GetEnvironmentVariable("GTM_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Goertek", "GTM");
Directory.CreateDirectory(parent);
string root = Path.Combine(parent, demo ? "DEMO" : "Production");
string sessionFile = Path.Combine(parent, demo ? ".demo-session" : ".station-session");
FileStream lease;
try
{
    lease = new FileStream(sessionFile + ".lock", FileMode.OpenOrCreate,
        FileAccess.ReadWrite, FileShare.None);
}
catch (IOException) when (File.Exists(sessionFile))
{
    var previous = File.ReadAllText(sessionFile);
    if (Uri.TryCreate(previous, UriKind.Absolute, out var uri) && uri.Scheme == "http" && uri.Host == "127.0.0.1")
        Process.Start(new ProcessStartInfo(previous) { UseShellExecute = true });
    return;
}
using var instance = lease;
if (demo && File.Exists(Path.Combine(root, "reset.request"))) Directory.Move(root, root + "-backup-" + Guid.NewGuid().ToString("N")[..8]);
Directory.CreateDirectory(Path.Combine(root, "data"));
var book = Path.Combine(root, "data", "GTM_MASTER.xlsx");
if (!File.Exists(book)) File.Copy(Path.Combine(AppContext.BaseDirectory, "resources", "PTCC_MASTER.xlsx"), book);
var clock = new DemoClock();
using var station = new Station(root, demo ? clock : null);
if (demo) { station.EnableDemo(); station.InitializeDemo(clock); }
var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, e) => { e.Cancel = true; finished.TrySetResult(); };
Process? player = null;
void Sound(bool active)
{
    if (!OperatingSystem.IsMacOS()) return;
    if (player is { HasExited: false }) { if (!active) player.Kill(); return; }
    player?.Dispose(); player = null;
    if (active) player = Process.Start(new ProcessStartInfo("/usr/bin/afplay") { ArgumentList = { Path.Combine(AppContext.BaseDirectory, "resources", "alert.wav") } });
}
using var gate = new SemaphoreSlim(1);
await using var host = new WorkspaceHost(station, gate, Sound, exit: () => finished.TrySetResult());
await host.Start();
using var stopping = host.Stopping.Register(() => finished.TrySetResult());
if (!OperatingSystem.IsWindows())
{
    using var link = new FileStream(sessionFile, new FileStreamOptions
    {
        Mode = FileMode.Create,
        Access = FileAccess.Write,
        UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
    });
    using var writer = new StreamWriter(link);
    writer.Write(host.LaunchUrl);
}
if (args.Contains("--headless")) Console.WriteLine(host.LaunchUrl);
else host.Open();
try { await finished.Task; }
finally { Sound(false); File.Delete(sessionFile); }
