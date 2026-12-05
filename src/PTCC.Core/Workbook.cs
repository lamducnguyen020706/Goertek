using System.Globalization;
using System.Security.Cryptography;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
namespace Ptcc;

internal sealed class Book : IDisposable
{
    readonly SpreadsheetDocument doc;
    internal static readonly string[] TaskHeaders = "Mã công việc|Tên công việc|Mô tả|Bộ phận phụ trách|Người phụ trách|Chu kỳ|Quy tắc lập lịch|Giờ thông báo|Hạn hoàn thành|Kết quả cần có|Bắt buộc nộp tệp|Định dạng tệp|Mức ưu tiên|Kích hoạt|Ghi chú|Ca áp dụng|Tên công việc (Trung)|Mô tả (Trung)|Kết quả cần có (Trung)|Nhắc lại sau (phút)|Độ lệch ngày hạn|Tên công việc (Anh)|Mô tả (Anh)|Kết quả cần có (Anh)".Split('|');
    internal static readonly string[] RegHeaders = "Mã lượt|Ngày làm việc|Ca|Bắt đầu ca|Kết thúc ca|Mã công việc|Tên công việc|Người phụ trách được giao|Thời gian theo lịch|Hạn hoàn thành|Trạng thái|Kết quả|Người nhận|Thời điểm nhận|Người thực hiện|Người nộp|Thời điểm nộp|Ghi chú thực hiện|Tệp đã nộp|Phiên bản nộp".Split('|');
    public Book(string path, bool edit = false) { doc = SpreadsheetDocument.Open(path, edit); }
    WorksheetPart Sheet(string name)
    {
        var part = doc.WorkbookPart!;
        var sheet = part.Workbook!.Sheets!.Elements<Sheet>().Single(s => s.Name == name);
        return (WorksheetPart)part.GetPartById(sheet.Id!);
    }
    string Value(Cell? c)
    {
        if (c == null) return "";
        if (c.DataType?.Value == CellValues.SharedString) return doc.WorkbookPart!.SharedStringTablePart!.SharedStringTable!.Elements<SharedStringItem>().ElementAt(int.Parse(c.InnerText)).InnerText;
        return c.InnerText;
    }
    static int Col(Cell c) => c.CellReference!.Value!.TakeWhile(char.IsLetter).Aggregate(0, (n, ch) => 26 * n + ch - 'A' + 1) - 1;
    Dictionary<string, int> Columns(WorksheetPart p, uint header, string[] names)
    {
        var row = p.Worksheet!.Descendants<Row>().Single(r => r.RowIndex!.Value == header);
        var map = row.Elements<Cell>().Where(c => Value(c) != "").ToDictionary(Value, Col);
        if (names.Any(k => !map.ContainsKey(k))) throw new InvalidDataException("schema");
        return map;
    }
    public List<Job> Jobs()
    {
        var p = Sheet("Tasks"); var map = Columns(p, 1, TaskHeaders[..21]);
        foreach (var cell in p.Worksheet!.Descendants<Row>().First().Elements<Cell>()) if (Value(cell) != "") map[Value(cell)] = Col(cell);
        var result = new List<Job>();
        foreach (var r in p.Worksheet!.Descendants<Row>().Where(r => r.RowIndex!.Value > 1))
        {
            var cells = r.Elements<Cell>().ToDictionary(Col);
            var f = TaskHeaders.Select(h => map.TryGetValue(h, out var column) ? Value(cells.GetValueOrDefault(column)) : "").ToArray();
            if (f[0] == "") continue;
            foreach (int i in new[] { 7, 8 }) if (double.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var serial)) f[i] = TimeOnly.FromDateTime(DateTime.FromOADate(serial)).ToString("HH:mm:ss").Replace(":00:00", ":00");
            for (int i = 7; i <= 8; i++) if (f[i].Length == 8 && f[i].EndsWith(":00")) f[i] = f[i][..5];
            result.Add(Job.From(f));
        }
        if (result.Select(x => x.Id).Distinct().Count() != result.Count) throw new InvalidDataException("conflict");
        return result;
    }
    uint Style(uint format)
    {
        var styles = doc.WorkbookPart!.WorkbookStylesPart!.Stylesheet!;
        var formats = styles.CellFormats!;
        var list = formats.Elements<CellFormat>().ToList(); int i = list.FindIndex(f => f.NumberFormatId?.Value == format);
        if (i >= 0) return (uint)i;
        formats.Append(new CellFormat { NumberFormatId = format, ApplyNumberFormat = true }); formats.Count = (uint)list.Count + 1; styles.Save(); return (uint)list.Count;
    }
    void Put(Row row, int column, object? val)
    {
        var c = row.Elements<Cell>().FirstOrDefault(x => Col(x) == column);
        if (c == null)
        {
            var after = row.Elements<Cell>().FirstOrDefault(x => Col(x) > column);
            c = new Cell { CellReference = ((char)('A' + column)).ToString() + row.RowIndex!.Value };
            row.InsertBefore(c, after);
        }
        c.RemoveAllChildren(); c.DataType = null;
        switch (val)
        {
            case null or "": break;
            case int n: c.CellValue = new(n); break;
            case DateOnly d: c.StyleIndex = Style(14); c.CellValue = new(d.ToDateTime(TimeOnly.MinValue).ToOADate()); break;
            case DateTime dt: c.StyleIndex = Style(22); c.CellValue = new(dt.ToOADate()); break;
            case TimeOnly t: c.StyleIndex = Style(20); c.CellValue = new(t.ToTimeSpan().TotalDays); break;
            default: c.DataType = CellValues.InlineString; c.InlineString = new(new Text(val.ToString()!) { Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve }); break;
        }
    }
    static Row RowAt(SheetData data, uint i)
    {
        var row = data.Elements<Row>().FirstOrDefault(r => r.RowIndex!.Value == i);
        if (row != null) return row;
        row = new Row { RowIndex = i }; data.InsertBefore(row, data.Elements<Row>().FirstOrDefault(r => r.RowIndex!.Value > i)); return row;
    }
    static void Resize(WorksheetPart p, string name, uint start, uint end, int count)
    {
        var table = p.TableDefinitionParts.Single(t => t.Table!.Name == "tbl" + name).Table!;
        table.Reference = $"A{start}:{(char)('A' + count - 1)}{Math.Max(start + 1, end)}";
        if (table.AutoFilter != null) table.AutoFilter.Reference = table.Reference;
        if (p.Worksheet!.SheetDimension is { } dim) dim.Reference = $"A1:{(char)('A' + count - 1)}{Math.Max(start + 1, end)}";
        table.Save(); p.Worksheet!.Save();
    }
    public void Apply(Edit edit)
    {
        var jobs = Jobs(); var current = jobs.SingleOrDefault(j => j.Id == edit.Proposed.Id);
        if (current == edit.Proposed) return;
        if (current != edit.Original) throw new InvalidDataException("conflict");
        var p = Sheet("Tasks");
        var header = p.Worksheet!.GetFirstChild<SheetData>()!.Elements<Row>().First();
        var taskTable = p.TableDefinitionParts.Single(t => t.Table!.Name == "tblTasks").Table!;
        for (int i = 21; i < TaskHeaders.Length; i++)
        {
            if (!header.Elements<Cell>().Any(c => Value(c) == TaskHeaders[i])) Put(header, i, TaskHeaders[i]);
            if (!taskTable.TableColumns!.Elements<TableColumn>().Any(c => c.Name == TaskHeaders[i])) taskTable.TableColumns.Append(new TableColumn { Id = (uint)(i + 1), Name = TaskHeaders[i] });
        }
        taskTable.TableColumns!.Count = (uint)TaskHeaders.Length;
        var map = Columns(p, 1, TaskHeaders); var data = p.Worksheet!.GetFirstChild<SheetData>()!;
        var row = data.Elements<Row>().FirstOrDefault(r => Value(r.Elements<Cell>().FirstOrDefault(c => Col(c) == map[TaskHeaders[0]])) == edit.Proposed.Id)
            ?? RowAt(data, 1 + data.Elements<Row>().Max(r => r.RowIndex!.Value));
        var f = edit.Proposed.Fields();
        for (int i = 0; i < f.Length; i++)
        {
            object value = f[i];
            if (i is 7 or 8 && f[i] != "") value = Calendar.Clock(f[i]);
            if (i is 19 or 20 && int.TryParse(f[i], out var number)) value = number;
            Put(row, map[TaskHeaders[i]], value);
        }
        Resize(p, "Tasks", 1, data.Elements<Row>().Max(r => r.RowIndex!.Value), f.Length);
    }
    public void Remove(Job original)
    {
        var current = Jobs().SingleOrDefault(j => j.Id == original.Id);
        if (current == null) return;
        if (current != original) throw new InvalidDataException("conflict");
        var p = Sheet("Tasks");
        var header = p.Worksheet!.GetFirstChild<SheetData>()!.Elements<Row>().First();
        var taskTable = p.TableDefinitionParts.Single(t => t.Table!.Name == "tblTasks").Table!;
        for (int i = 21; i < TaskHeaders.Length; i++)
        {
            if (!header.Elements<Cell>().Any(c => Value(c) == TaskHeaders[i])) Put(header, i, TaskHeaders[i]);
            if (!taskTable.TableColumns!.Elements<TableColumn>().Any(c => c.Name == TaskHeaders[i])) taskTable.TableColumns.Append(new TableColumn { Id = (uint)(i + 1), Name = TaskHeaders[i] });
        }
        taskTable.TableColumns!.Count = (uint)TaskHeaders.Length;
        var map = Columns(p, 1, TaskHeaders); var data = p.Worksheet!.GetFirstChild<SheetData>()!;
        var row = data.Elements<Row>().Single(r => Value(r.Elements<Cell>().FirstOrDefault(c => Col(c) == map[TaskHeaders[0]])) == original.Id);
        row.Remove(); Resize(p, "Tasks", 1, data.Elements<Row>().Max(r => r.RowIndex!.Value), TaskHeaders.Length);
    }
    public DateOnly? Period(string name)
    {
        var p = Sheet(name); var cell = p.Worksheet!.Descendants<Cell>().FirstOrDefault(c => c.CellReference == "B1");
        return double.TryParse(Value(cell), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? DateOnly.FromDateTime(DateTime.FromOADate(d)) : null;
    }
    public void Register(string name, DateOnly from, DateOnly to, List<Slot> slots)
    {
        var p = Sheet(name); var map = Columns(p, 4, RegHeaders); var data = p.Worksheet!.GetFirstChild<SheetData>()!;
        var old = Period(name);
        Put(RowAt(data, 1), 1, from); Put(RowAt(data, 2), 1, to);
        var ids = slots.Select(s => s.Id).ToHashSet();
        var keyed = new Dictionary<string, Row>(); uint last = 4;
        foreach (var row in data.Elements<Row>().Where(r => r.RowIndex!.Value > 4).ToList())
        {
            var id = Value(row.Elements<Cell>().FirstOrDefault(c => Col(c) == map[RegHeaders[0]]));
            if (old != from || (id != "" && !ids.Contains(id))) { row.Remove(); continue; }
            if (id != "") keyed.Add(id, row);
            last = Math.Max(last, row.RowIndex!.Value);
        }
        foreach (var s in slots)
        {
            var report = s.Submission;
            object?[] fields = [s.Id,s.Date,s.Shift,s.Start,s.End,s.Job.Id,s.Job.Name,s.Job.Owner,s.Scheduled,s.Deadline,
                report==null?"○":"✓",report?.Outcome,s.Ack,s.Acknowledged is {} a?Calendar.Local(a):null,report?.Performer,
                report?.Submitter,report==null?null:Calendar.Local(report.Submitted),report?.Note,
                report==null?null:string.Join("\n",report.Attachments.Select(f=>f.Path)),report?.Revision];
            if (!keyed.TryGetValue(s.Id, out var row)) row = RowAt(data, ++last);
            for (int i = 0; i < fields.Length; i++) Put(row, map[RegHeaders[i]], fields[i]);
        }
        var head = RowAt(data, 4); Put(head, 20, "Cách ghi nhận người nhận");
        var table = p.TableDefinitionParts.Single(t => t.Table!.Name == "tbl" + name).Table!;
        if (!table.TableColumns!.Elements<TableColumn>().Any(c => c.Name == "Cách ghi nhận người nhận"))
        {
            table.TableColumns.Append(new TableColumn { Id = 21, Name = "Cách ghi nhận người nhận" }); table.TableColumns.Count = 21;
        }
        foreach (var s in slots) { var row = data.Elements<Row>().Single(r => r.Elements<Cell>().Any(c => Col(c) == map[RegHeaders[0]] && Value(c) == s.Id)); Put(row, 20, s.AckMethod); }
        Resize(p, name, 4, last, RegHeaders.Length + 1);
    }
    public void Verify(string name, List<Slot> slots)
    {
        var expected = slots.ToDictionary(s => s.Id);
        var p = Sheet(name); var map = Columns(p, 4, RegHeaders);
        foreach (var row in p.Worksheet!.Descendants<Row>().Where(r => r.RowIndex!.Value > 4))
        {
            var cells = row.Elements<Cell>().ToDictionary(Col);
            string Field(int i) => Value(cells.GetValueOrDefault(map[RegHeaders[i]]));
            string id = Field(0); if (id == "") continue;
            if (!expected.Remove(id, out var s)) throw new InvalidDataException("verify");
            var report = s.Submission;
            if (Field(5) != s.Job.Id || Field(2) != s.Shift || Field(7) != s.Job.Owner || Field(10) != (report == null ? "○" : "✓") ||
                Field(11) != (report?.Outcome ?? "") || Field(12) != s.Ack || Field(14) != (report?.Performer ?? "") ||
                Field(15) != (report?.Submitter ?? "") || Field(17) != (report?.Note ?? "") ||
                Field(18) != (report == null ? "" : string.Join("\n", report.Attachments.Select(f => f.Path))) ||
                Field(19) != (report?.Revision.ToString() ?? "")) throw new InvalidDataException("verify");
        }
        if (expected.Count != 0) throw new InvalidDataException("verify");
    }
    public void Dispose() => doc.Dispose();
}
public sealed partial class Station
{
    string LocalWorkbook => Path.Combine(Root, "data", "GTM_MASTER.xlsx");
    public string WorkbookPath => IsDemo ? LocalWorkbook : Get("external", LocalWorkbook);
    public void ChooseWorkbook(string path) { Guard(); if (IsDemo) throw new InvalidOperationException("demo"); using (var b = new Book(path)) _ = b.Jobs(); if (Pending > 0) throw new InvalidOperationException("pending"); Set("external", Path.GetFullPath(path)); Set("fingerprint", ""); }
    static string Fingerprint(string path) { using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); return Convert.ToHexString(SHA256.HashData(f)); }
    (DateOnly Start, DateOnly End) Period(string name, DateOnly? old)
    {
        var today = DateOnly.FromDateTime(LocalNow);
        var start = new DateOnly(today.Year, name == "Month" ? today.Month : 1 + 3 * ((today.Month - 1) / 3), 1);
        var months = name == "Month" ? 1 : 3;
        var cutoff = RegisterCutoff(start);
        if (LocalNow < cutoff) start = start.AddMonths(-months);
        if (old > start) start = old.Value;
        return (start, start.AddMonths(months).AddDays(-1));
    }
    public DateTime RegisterCutoff(DateOnly start)
    {
        var boundary = start.AddDays(-1);
        var cutoff = PlanOn(boundary) is null ? start.ToDateTime(TimeOnly.MinValue) : ShiftCalendar.Window(Plans(), boundary, "NIGHT").End;
        return Slots(boundary, boundary).Select(s => s.End).Append(cutoff).Max();
    }
    public bool Sync()
    {
        if (IsDemo && Get("demoPause") == "1") { SyncMessage = "DEMO · Excel paused"; return false; }
        string path = WorkbookPath; string? temp = null;
        try
        {
            var hash = Fingerprint(path);
            var work = Rows("SELECT k,kind,v FROM outbox ORDER BY rowid");
            var periods = new Dictionary<string, (DateOnly Start, DateOnly End)>();
            List<Job> definitions; bool rollover = false;
            using (var book = new Book(path))
            {
                definitions = book.Jobs();
                foreach (var name in new[] { "Month", "Quarter" })
                {
                    var old = book.Period(name); periods[name] = Period(name, old); rollover |= old != periods[name].Start;
                }
            }
            void Validate(List<Job> jobs)
            {
                foreach (var j in jobs)
                {
                    if (Rows("SELECT k FROM tombstones WHERE k=$p0", j.Id).Count != 0) throw new InvalidDataException("archived");
                    if (j.Active == "YES" && Plans().Count == 0) throw new ArgumentException("plan");
                    foreach (var p in Plans().DefaultIfEmpty(new(DateOnly.FromDateTime(LocalNow), new(8, 0), new(20, 0)))) j.Validate(p, Active);
                }
            }
            Validate(definitions);
            if (work.Count > 0 || rollover)
            {
                temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp"; File.Copy(path, temp);
                using (var book = new Book(temp, true))
                {
                    foreach (var e in work.Where(r => r[1] == "archive")) book.Remove(Read<Job>(e[2]));
                    foreach (var e in work.Where(r => r[1] == "task")) book.Apply(Read<Edit>(e[2]));
                    definitions = book.Jobs(); Validate(definitions);
                    foreach (var (name, span) in periods) book.Register(name, span.Start, span.End, Slots(span.Start, span.End));
                }
                using var original = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                if (Convert.ToHexString(SHA256.HashData(original)) != hash) throw new IOException("conflict");
                var backup = rollover ? Path.Combine(Root, "backups", "period-" + Guid.NewGuid().ToString("N") + ".xlsx") : path + ".previous";
                File.Replace(temp, path, backup); temp = null;
                using var verify = new Book(path);
                if (!verify.Jobs().SequenceEqual(definitions)) throw new IOException("verify");
                foreach (var (name, span) in periods) verify.Verify(name, Slots(span.Start, span.End));
            }
            Atomic(() =>
            {
                var before = Jobs().ToDictionary(j => j.Id);
                foreach (var j in definitions)
                {
                    if (before.Remove(j.Id, out var prev) && prev == j) continue;
                    Exec("INSERT INTO jobs VALUES($p0,$p1) ON CONFLICT(k) DO UPDATE SET v=excluded.v", j.Id, Json(j)); Version("task", j.Id, Json(j)); Set("dirty", "1");
                }
                foreach (var deleted in before.Values) { Exec("DELETE FROM jobs WHERE k=$p0", deleted.Id); Version("archive", deleted.Id, Json(deleted)); Exec("INSERT OR IGNORE INTO tombstones VALUES($p0,$p1)", deleted.Id, Now.ToString("O")); Set("dirty", "1"); }
                foreach (var row in work) Exec("DELETE FROM outbox WHERE k=$p0", row[0]);
                Set("fingerprint", Fingerprint(path)); Set("lastSync", Now.ToString("O"));
            }); SyncMessage = ""; return true;
        }
        catch (Exception e) { if (SyncMessage != e.Message) Diagnostic("Excel", e.Message); SyncMessage = e.Message; return false; }
        finally { if (temp != null && File.Exists(temp)) File.Delete(temp); }
    }
}
