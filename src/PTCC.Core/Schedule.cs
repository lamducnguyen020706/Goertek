using System.Globalization;
using System.Text.RegularExpressions;
namespace Ptcc;

public sealed record Plan(DateOnly Effective, TimeOnly Day, TimeOnly Night)
{
    public (DateTime Start, DateTime End) Window(DateOnly date, string shift)
    {
        if (Day >= Night || shift is not ("DAY" or "NIGHT")) throw new ArgumentException("plan");
        return shift == "DAY" ? (date.ToDateTime(Day), date.ToDateTime(Night))
            : (date.ToDateTime(Night), date.AddDays(1).ToDateTime(Day));
    }
    public DateTime Resolve(DateOnly date, string shift, TimeOnly clock)
    {
        var (start, end) = Window(date, shift);
        var at = date.ToDateTime(clock);
        if (at < start) at = at.AddDays(1);
        return at < end ? at : throw new ArgumentException("time");
    }
}
public sealed record Job(string Id, string Name, string Description = "", string Department = "", string Owner = "",
 string Cycle = "", string Rule = "", string Time = "", string Due = "", string Output = "", string Files = "", string Extensions = "",
 string Priority = "", string Active = "NO", string Note = "", string Shifts = "", string Chinese = "", string ChineseDescription = "",
 string ChineseOutput = "", string Reminder = "", string Offset = "", string English = "", string EnglishDescription = "", string EnglishOutput = "")
{
    public string[] Fields() => [Id, Name, Description, Department, Owner, Cycle, Rule, Time, Due, Output, Files, Extensions, Priority, Active, Note, Shifts, Chinese, ChineseDescription, ChineseOutput, Reminder, Offset, English, EnglishDescription, EnglishOutput];
    public static Job From(string[] a) => new(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10], a[11], a[12], a[13], a[14], a[15], a[16], a[17], a[18], a[19], a[20], a.ElementAtOrDefault(21) ?? "", a.ElementAtOrDefault(22) ?? "", a.ElementAtOrDefault(23) ?? "");
    public void Validate(Plan plan, Func<string, bool> employee)
    {
        if (!Regex.IsMatch(Id, @"^[A-Za-z0-9_-]{1,64}$") || string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("name");
        if (Active != "YES") return;
        if (!employee(Owner)) throw new ArgumentException("employee");
        if (Files is not ("YES" or "NO")) throw new ArgumentException("files");
        if (Reminder != "" && (!int.TryParse(Reminder, out int m) || m < 1 || m > 10080)) throw new ArgumentException("reminder");
        if (Shifts is not ("DAY" or "NIGHT" or "DAY,NIGHT")) throw new ArgumentException("shift");
        _ = Calendar.Matches(Cycle, Rule, plan.Effective);
        foreach (var shift in Shifts.Split(','))
        {
            var at = plan.Resolve(plan.Effective, shift, Calendar.Clock(Time));
            _ = Deadline(plan.Effective, at);
        }
    }
    public DateTime? Deadline(DateOnly date, DateTime at)
    {
        if (Due == "") return null;
        if (Offset is not ("0" or "1")) throw new ArgumentException("deadline");
        var d = date.AddDays(int.Parse(Offset)).ToDateTime(Calendar.Clock(Due));
        return d >= at ? d : throw new ArgumentException("deadline");
    }
}
public static class Calendar
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
    public static DateTime Local(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, Zone).DateTime;
    public static DateTimeOffset Instant(DateTime local) => new(local, Zone.GetUtcOffset(local));
    public static TimeOnly Clock(string s) => TimeOnly.TryParseExact(s, ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : throw new ArgumentException("time");
    public static readonly string[] Weekdays = ["MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"];
    public static DateOnly Monday(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    public static bool Matches(string cycle, string rule, DateOnly date)
    {
        if (cycle is "D" or "W")
        {
            var list = rule.Split(',');
            if (list.Distinct().Count() != list.Length || list.Except(Weekdays).Any()) throw new ArgumentException("rule");
            return list.Contains(Weekdays[((int)date.DayOfWeek + 6) % 7]);
        }
        if (cycle == "ONCE" && rule.StartsWith("DATE=") && DateOnly.TryParseExact(rule[5..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var once)) return date == once;
        if (cycle == "M" && rule == "LAST_DAY") return date.Day == DateTime.DaysInMonth(date.Year, date.Month);
        var m = Regex.Match(rule, cycle == "Q" ? @"^MONTH=([1-3]);DAY=(\d{1,2})$" : @"^DAY=(\d{1,2}(?:,\d{1,2})*)$");
        if (cycle is not ("Q" or "M") || !m.Success) throw new ArgumentException("rule");
        var days = m.Groups[m.Groups.Count - 1].Value.Split(',').Select(int.Parse).ToArray();
        if (days.Any(i => i < 1 || i > 31) || days.Distinct().Count() != days.Length) throw new ArgumentException("rule");
        return days.Contains(date.Day) && (cycle != "Q" || (date.Month - 1) % 3 + 1 == int.Parse(m.Groups[1].Value));
    }
}

public static class ShiftCalendar
{
    public static (DateTime Start, DateTime End) Window(IReadOnlyList<Plan> plans, DateOnly day, string shift)
    {
        var plan = plans.LastOrDefault(p => p.Effective <= day) ?? throw new ArgumentException("plan");
        var window = plan.Window(day, shift);
        if (shift == "NIGHT" && plans.FirstOrDefault(p => p.Effective == day.AddDays(1)) is { } next)
            window.End = day.AddDays(1).ToDateTime(next.Day);
        return window;
    }
    public static DateTime Resolve(DateTime start, DateTime end, DateOnly day, TimeOnly clock)
    {
        var at = day.ToDateTime(clock);
        if (at < start) at = at.AddDays(1);
        return at < end ? at : throw new ArgumentException("time");
    }
}
