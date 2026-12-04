using System.Text.Json;
namespace Ptcc;

public sealed record LegacyMarker(string Sheet, int Row, string Date, string Task, string Marker);
public sealed partial class Station
{
    public void ImportProvenance(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path)); var root = doc.RootElement;
        string source = root.GetProperty("sha256").GetString()!;
        if (Get("import:" + source) != "") return;
        Atomic(() =>
        {
            Exec("CREATE TABLE IF NOT EXISTS legacy(source TEXT,sheet TEXT,row_num INTEGER,task TEXT,day TEXT,marker TEXT, UNIQUE(source,sheet,row_num,task,day))");
            foreach (var mark in root.GetProperty("markers").EnumerateArray())
                Exec("INSERT OR IGNORE INTO legacy VALUES($p0,$p1,$p2,$p3,$p4,$p5)", source, mark.GetProperty("sheet").GetString(), mark.GetProperty("row").GetInt32(), mark.GetProperty("task").ToString(), mark.GetProperty("date").ToString(), mark.GetProperty("marker").ToString());
            Set("import:" + source, Now.ToString("O"));
        });
    }
    public List<LegacyMarker> Legacy()
    {
        if (Rows("SELECT name FROM sqlite_master WHERE name='legacy'").Count == 0) return [];
        return Rows("SELECT sheet,row_num,day,task,marker FROM legacy ORDER BY day DESC,task,sheet").Select(r => new LegacyMarker(r[0], int.Parse(r[1]), r[2], r[3], r[4])).ToList();
    }
}
