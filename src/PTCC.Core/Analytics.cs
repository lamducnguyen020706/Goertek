namespace Ptcc;

public sealed record AnalysisRow(Slot Slot, DateTimeOffset? FirstSubmit, DateTimeOffset? FirstAck);
public sealed record Measure(string Code, int Numerator, int? Denominator, IReadOnlyList<string> Records)
{
    public double? Percent => Denominator > 0 ? 100.0 * Numerator / Denominator : null;
}
public static class Analytics
{
    public static IReadOnlyList<Measure> Calculate(IEnumerable<AnalysisRow> source, DateTimeOffset instant)
    {
        var rows = source.GroupBy(r => r.Slot.Id).Select(g => g.First()).ToList();
        var local = Calendar.Local(instant);
        bool Submitted(AnalysisRow r) => r.FirstSubmit is { } t && t <= instant;
        var started = rows.Where(r => r.Slot.Scheduled <= local).ToList();
        var submitted = started.Where(Submitted).ToList();
        var matured = started.Where(r => r.Slot.Deadline is { } d && d < local).ToList();
        var ontime = matured.Where(r => Submitted(r) && Calendar.Local(r.FirstSubmit!.Value) <= r.Slot.Deadline).ToList();
        Measure Make(string code, IEnumerable<AnalysisRow> selected, int? denominator = null)
        {
            var ids = selected.Select(r => r.Slot.Id).ToArray(); return new(code, ids.Length, denominator, ids);
        }
        return [
            Make("completion",submitted,started.Count),Make("compliance",ontime,matured.Count),
            Make("ontime",submitted.Where(r=>r.Slot.Deadline is {} deadline && Calendar.Local(r.FirstSubmit!.Value)<=deadline),submitted.Count(r=>r.Slot.Deadline!=null)),
            Make("pending",started.Where(r=>!Submitted(r))),Make("overdue",matured.Where(r=>!Submitted(r))),
            Make("planned",rows),Make("started",started),Make("submitted",submitted),
            Make("period",submitted,rows.Count),Make("attention",started.Where(r=>!Submitted(r))),
            Make("upcoming",rows.Where(r=>r.Slot.Scheduled>local&&!Submitted(r))),
            Make("late",submitted.Where(r=>r.Slot.Deadline is {} d&&Calendar.Local(r.FirstSubmit!.Value)>d)),
            Make("nodata",submitted.Where(r=>r.Slot.Submission?.Outcome=="NO_DATA"),submitted.Count),
            Make("substitute",submitted.Where(r=>r.Slot.Submission?.Performer!=r.Slot.Job.Owner),submitted.Count),
            Make("anomaly",rows.Where(r=>r.FirstSubmit is {} t&&Calendar.Local(t)<r.Slot.Scheduled))
        ];
    }
    public static (double? Median, double? P90, int Coverage) Duration(IEnumerable<AnalysisRow> rows, bool acknowledgement)
    {
        var seconds = rows.Select(r => (Row: r, At: acknowledgement ? r.FirstAck : r.FirstSubmit))
            .Where(x => x.At != null && Calendar.Local(x.At.Value) >= x.Row.Slot.Scheduled)
            .Select(x => (Calendar.Local(x.At!.Value) - x.Row.Slot.Scheduled).TotalSeconds).Order().ToArray();
        double? Percentile(double p)
        {
            if (seconds.Length == 0) return null;
            double position = (seconds.Length - 1) * p; int floor = (int)position;
            return seconds[floor] + (seconds[(int)Math.Ceiling(position)] - seconds[floor]) * (position - floor);
        }
        return (Percentile(.5), Percentile(.9), seconds.Length);
    }
}
public sealed partial class Station
{
    public List<AnalysisRow> Analysis(DateOnly from, DateOnly to) => Slots(from, to).Select(s =>
    {
        var first = Revisions(s.Id).OrderBy(r => r.Revision).FirstOrDefault();
        var ack = Rows("SELECT stamp FROM acknowledgements WHERE slot=$p0 ORDER BY stamp LIMIT 1", s.Id).FirstOrDefault();
        return new AnalysisRow(s, first?.Submitted, ack == null ? null : DateTimeOffset.Parse(ack[0]));
    }).ToList();
}

public sealed partial class Station
{
    public void SaveView(string name, string json) { Set("view:" + name, json); }
    public Dictionary<string, string> Views() => Rows("SELECT k,v FROM settings WHERE k LIKE 'view:%'").ToDictionary(r => r[0][5..], r => r[1]);
}
