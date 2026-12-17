namespace SalonMitra.Application.BusinessLogic;

public record DayShift(TimeOnly Start, TimeOnly End, int BreakMinutes, int GraceMinutes, TimeOnly? BreakStartsAt = null)
{
    public bool OverlapsBreak(TimeOnly from, TimeOnly to) =>
        BreakStartsAt is TimeOnly breakStart && BreakMinutes > 0 && to > breakStart
        && from.ToTimeSpan() < breakStart.ToTimeSpan().Add(TimeSpan.FromMinutes(BreakMinutes));
}
public record DayResult(int WorkedMinutes, int LateMinutes, int EarlyMinutes, int OvertimeMinutes);

public static class AttendanceRules
{
    /// <summary>
    /// Times are the salon's local clock. A shift that ends before it starts runs past midnight.
    /// Late counts only beyond the grace period. Overtime is time worked beyond the shift's length less its break.
    /// </summary>
    public static DayResult Evaluate(DateTime checkIn, DateTime checkOut, int breakMinutes, DayShift? shift)
    {
        var worked = Math.Max(0, (int)(checkOut - checkIn).TotalMinutes - breakMinutes);
        if (shift is null) return new(worked, 0, 0, 0);

        var start = checkIn.Date + shift.Start.ToTimeSpan();
        var end = checkIn.Date + shift.End.ToTimeSpan();
        if (end <= start) end = end.AddDays(1);
        var late = Math.Max(0, (int)(checkIn - start).TotalMinutes);
        var early = Math.Max(0, (int)(end - checkOut).TotalMinutes);
        var due = Math.Max(0, (int)(end - start).TotalMinutes - shift.BreakMinutes);
        return new(worked, late > shift.GraceMinutes ? late : 0, early, Math.Max(0, worked - due));
    }
}
