using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Ptcc;

public sealed partial class Station
{
    public string Backup()
    {
        Guard();
        var folder = Path.Combine(Root, "backups", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "data"));
        var target = Path.Combine(folder, "data", "PTCC.sqlite");
        using (var dest = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Pooling = false }.ToString()))
        {
            dest.Open(); db.BackupDatabase(dest);
            using var cmd = dest.CreateCommand(); cmd.CommandText = "DELETE FROM settings WHERE k='external'"; cmd.ExecuteNonQuery();
        }
        File.Copy(WorkbookPath, Path.Combine(folder, "data", "GTM_MASTER.xlsx"));
        foreach (var config in Directory.GetFiles(Path.Combine(Root, "config"))) File.Copy(config, Path.Combine(Directory.CreateDirectory(Path.Combine(folder, "config")).FullName, Path.GetFileName(config)));
        foreach (var r in Rows("SELECT v FROM reports")) foreach (var f in Read<Report>(r[0]).Attachments)
        {
            var path = Path.Combine(folder, f.Path);
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(Path.Combine(Root, f.Path), path);
            }
        }
        ValidateSnapshot(folder);
        var output = Path.Combine(Root, "backups", $"GTM-{Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.zip");
        ZipFile.CreateFromDirectory(folder, output, CompressionLevel.Fastest, false); Directory.Delete(folder, true); TrimBackups(); return output;
    }
    static void ValidateSnapshot(string root)
    {
        var database=Path.Combine(root,"data","PTCC.sqlite");
        if(!File.Exists(database)||new FileInfo(database).Length==0)throw new InvalidDataException("database");
        using var snapshot=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=database,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
        snapshot.Open();
        using var check=snapshot.CreateCommand();check.CommandText="PRAGMA integrity_check";
        if(check.ExecuteScalar()?.ToString()!="ok")throw new InvalidDataException("database");
        using var b=new Book(Path.Combine(root,"data","GTM_MASTER.xlsx"));_=b.Jobs();
        using var reports=snapshot.CreateCommand();reports.CommandText="SELECT v FROM reports";
        using var reader=reports.ExecuteReader();
        while(reader.Read())foreach(var f in Read<Report>(reader.GetString(0)).Attachments)
        {
            var path = Path.GetFullPath(Path.Combine(root, f.Path));
            if (!path.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("files");
            using var stream = File.OpenRead(path);
            if (stream.Length != f.Size || Convert.ToHexString(SHA256.HashData(stream)) != f.Sha256) throw new InvalidDataException("files");
        }
    }
    public string RestoreCopy(string zip, string parent)
    {
        Guard(); Backup();
        var dir = Directory.CreateDirectory(Path.Combine(parent, "GTM-restored-" + Guid.NewGuid().ToString("N"))).FullName;
        using(var archive=ZipFile.OpenRead(zip)){
            foreach(var entry in archive.Entries){
                string normalized=entry.FullName.Replace('\\','/');var first=normalized.Split('/')[0];
                if(first is not ("data" or "config" or "attachments"))throw new InvalidDataException("files");
                string dest=Path.GetFullPath(Path.Combine(dir,normalized));
                if(!dest.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("files");
            }
            archive.ExtractToDirectory(dir);
        }
        ValidateSnapshot(dir);
        var runtime=File.Exists(Path.Combine(AppContext.BaseDirectory,"GTM.exe"))?AppContext.BaseDirectory:Root;
        foreach (var file in Directory.GetFiles(runtime)) if (Path.GetExtension(file) is ".dll" or ".json" or ".exe" or ".dat") File.Copy(file, Path.Combine(dir, Path.GetFileName(file)));
        foreach (var sub in Directory.GetDirectories(runtime))
        {
            var name = Path.GetFileName(sub);
            if (name is "DEMO" or "demo-materials" or "attachments" or "data" or "recovery" or "logs" or "backups" or "config" || dir.StartsWith(sub + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || dir == sub) continue;
            foreach (var path in Directory.GetFiles(sub, "*", SearchOption.AllDirectories))
            {
                var dest = Path.Combine(dir, Path.GetRelativePath(runtime, path)); Directory.CreateDirectory(Path.GetDirectoryName(dest)!); File.Copy(path, dest);
            }
        }
        return dir;
    }
}
public interface IBeacon
{
    string Model { get; }
    bool Connected { get; }
    ValueTask DemandAsync(bool on, CancellationToken token);
}
public sealed class SimulatedBeacon : IBeacon
{
    public string Model => "LTD-1101J";
    public bool Connected { get; private set; }
    public bool On { get; private set; }
    public void Connect(bool connected) { Connected = connected; if (!connected) On = false; }
    public ValueTask DemandAsync(bool on, CancellationToken token) { token.ThrowIfCancellationRequested(); On = Connected && on; return ValueTask.CompletedTask; }
}
public sealed partial class Station
{
    public HashSet<string> QueuedSlots() => Rows("SELECT k FROM outbox WHERE kind='slot'").Select(r => r[0]).ToHashSet();
}
