using System.Text;
namespace Ptcc;

public sealed partial class Station
{
    public void Diagnostic(string operation, string message)
    {
        var dir = Path.Combine(Root, "logs");
        try
        {
            string log = Path.Combine(dir, Now.ToString("yyyy-MM-dd") + ".log");
            File.AppendAllText(log, $"{Now:O} {operation} {message.ReplaceLineEndings(" ")}\n", Encoding.UTF8);
            int days = int.Parse(Get("retention", "30"));
            foreach (var f in Directory.GetFiles(dir, "*.log")) if (File.GetLastWriteTimeUtc(f) < Now.UtcDateTime.AddDays(-days)) File.Delete(f);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    public void Retention(int days) { Guard(); if (days is < 1 or > 3650) throw new ArgumentOutOfRangeException(nameof(days)); Set("retention", days.ToString()); }
    public void TrimBackups()
    {
        int days = int.Parse(Get("retention", "30"));
        foreach (var pattern in new[] { "GTM-*.zip", "period-*.xlsx" })
        {
            var files = Directory.GetFiles(Path.Combine(Root, "backups"), pattern).OrderByDescending(File.GetLastWriteTimeUtc).Skip(1);
            foreach (var f in files) if (File.GetLastWriteTimeUtc(f) < Now.UtcDateTime.AddDays(-days)) File.Delete(f);
        }
    }
}
