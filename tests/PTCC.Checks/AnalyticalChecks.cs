using Ptcc;
internal static class AnalyticalChecks
{
    public static void Run(Action<bool, string> check)
    {
        var date = new DateOnly(2026, 12, 4); var plan = new Plan(date, new(8, 0), new(20, 0)); var at = date.ToDateTime(new(9, 0)); var now = Calendar.Instant(at.AddHours(3));
        AnalysisRow Row(int n, int? submitMinutes, bool deadline = true, string outcome = "COMPLETED", string performer = "A")
        {
            var job = new Job("A", "Task", Owner: "A"); var report = submitMinutes is { } minutes ? new Report(1, "try" + n, outcome, performer, performer, "note", Calendar.Instant(at.AddMinutes(minutes)), [], "") : null;
            var slot = new Slot(n.ToString(), date, "DAY", job, plan, at.Date.AddHours(8), at.Date.AddHours(20), at, deadline ? at.AddHours(1) : null, Submission: report);
            return new(slot, report?.Submitted, submitMinutes != null ? Calendar.Instant(at.AddMinutes(n)) : null);
        }
        var rows = new[] { Row(1, 30), Row(2, 90, outcome: "NO_DATA", performer: "B"), Row(3, null), Row(4, 20, false), Row(5, null, false) };
        var m = Analytics.Calculate(rows, now).ToDictionary(x => x.Code);
        check(m["completion"].Numerator == 3 && m["completion"].Denominator == 5, "fixture completion 3/5");
        check(m["compliance"].Numerator == 1 && m["compliance"].Denominator == 3 && m["ontime"].Denominator == 2 && m["ontime"].Numerator == 1, "fixture compliance 1/3 includes unsubmitted deadline");
        check(m["pending"].Numerator == 2 && m["overdue"].Numerator == 1, "fixture pending versus overdue");
        check(m["nodata"].Numerator == 1 && m["nodata"].Denominator == 3 && m["substitute"].Numerator == 1, "fixture outcomes and substitution");
        check(m["late"].Numerator == 1 && m["late"].Records.SequenceEqual(new[] { "2" }), "fixture late drill-down");
        var durations = Analytics.Duration(rows, false);
        check(durations.Median == 1800 && durations.P90 == 4680 && durations.Coverage == 3, "fixture submission median and interpolated P90");
        var future = Row(6, null) with { Slot = Row(6, null).Slot with { Scheduled = at.AddHours(4) } };
        var extended = Analytics.Calculate(rows.Append(future), now).ToDictionary(x => x.Code);
        check(extended["planned"].Numerator == 6 && extended["completion"].Denominator == 5 && extended["upcoming"].Numerator == 1, "future excluded from completion denominator");
        var duplicate = Analytics.Calculate(rows.Concat(rows), now).ToDictionary(x => x.Code);
        check(duplicate["planned"].Numerator == 5, "duplicate rows counted once");
        var anomaly = Row(7, -10); check(Analytics.Calculate([anomaly], now).Single(m => m.Code == "anomaly").Numerator == 1 && Analytics.Duration([anomaly], false).Coverage == 0, "negative imported duration excluded");
    }
}
