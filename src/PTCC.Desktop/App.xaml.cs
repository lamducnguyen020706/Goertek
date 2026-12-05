using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Ptcc;
namespace Gtm;

public partial class App : Application
{
    Mutex? mutex;
    [DllImport("user32")] static extern bool PostMessage(IntPtr window, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string message);
    internal static readonly uint Wake = RegisterWindowMessage("Goertek.GTM.Show.v1");
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e); mutex = new Mutex(true, @"Local\Goertek.GTM.v1", out bool first);
        if (!first) { PostMessage(new IntPtr(0xffff), Wake, IntPtr.Zero, IntPtr.Zero); Shutdown(); return; }
        string stage = "Chuẩn bị thư mục dữ liệu";
        try
        {
            bool night = Array.Exists(e.Args, x => x == "--demo-night"); bool demo = night || Array.Exists(e.Args, x => x == "--demo") || File.Exists(Path.Combine(AppContext.BaseDirectory, "GTM.demo"));
            string demoName = night ? "DEMO-NIGHT" : "DEMO";
            if (demo)
            {
                var demoRoot = Path.Combine(AppContext.BaseDirectory, demoName);
                if (File.Exists(Path.Combine(demoRoot, "reset.request")))
                {
                    Directory.Move(demoRoot, demoRoot + "-backup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
                }
            }
            string root = demo ? Path.Combine(AppContext.BaseDirectory, demoName) : AppContext.BaseDirectory; Directory.CreateDirectory(Path.Combine(root, "data"));
            var book = Path.Combine(root, "data", "GTM_MASTER.xlsx");
            if (!File.Exists(book)) File.Copy(Path.Combine(AppContext.BaseDirectory, "resources", "PTCC_MASTER.xlsx"), book);
            var demoClock = new DemoClock();
            if (night)
            {
                var offsetFile = Path.Combine(root, "clock-offset.txt");
                if (File.Exists(offsetFile)) demoClock.Offset = TimeSpan.FromTicks(long.Parse(File.ReadAllText(offsetFile)));
                else
                {
                    var current = DateTimeOffset.UtcNow; var local = Ptcc.Calendar.Local(current);
                    demoClock.Offset = Ptcc.Calendar.Instant(local.Date.AddDays(1).AddHours(1).AddMinutes(58)) - current;
                    File.WriteAllText(offsetFile, demoClock.Offset.Ticks.ToString());
                }
            }
            stage = "Mở cơ sở dữ liệu của trạm";
            var station = new Station(root, demo ? demoClock : null);
            if (demo)
            {
                stage = "Khởi tạo dữ liệu demo";
                station.EnableDemo(); station.InitializeDemo(demoClock);
                foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "resources", "samples"))) { var target = Path.Combine(root, "samples", Path.GetFileName(file)); if (!File.Exists(target)) File.Copy(file, target); }
            }
            stage = "Khởi động cửa sổ và dịch vụ cục bộ";
            var main = new Main(station);
            if (demo) main.Title += night ? " · DEMO · SIMULATED TIME" : " · DEMO";
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await main.StartWorkspace();
            stage = "Mở trình duyệt mặc định";
            main.OpenWorkspace();
        }
        catch (Exception ex)
        {
            ShowStartupError(stage, ex);
            Shutdown(1);
        }
    }

    static void ShowStartupError(string stage, Exception error)
    {
        // Shell errors can include the URL used for the local browser session.
        string Redact(string value) => System.Text.RegularExpressions.Regex.Replace(value, @"#[0-9a-fA-F]{64}", "#[session]");
        string message = $"GTM không thể khởi động.\nBước gặp lỗi: {stage}\n{Redact(error.Message)}";
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Goertek", "GTM", "logs");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "startup-error.log");
            File.WriteAllText(path, $"{DateTimeOffset.Now:O} · {stage}\n{Redact(error.ToString())}");
            message += $"\n\nNhật ký lỗi: {path}";
        }
        catch (Exception logError) when (logError is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            message += $"\n{error.GetType().Name}";
        }
        MessageBox.Show(message, "GTM", MessageBoxButton.OK, MessageBoxImage.Error);
    }
    protected override void OnExit(ExitEventArgs e) { mutex?.Dispose(); base.OnExit(e); }
}
