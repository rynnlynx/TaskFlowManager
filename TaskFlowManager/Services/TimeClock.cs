using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;

namespace TaskFlowManager.Services;

public static class ManilaTime
{
    private static readonly TimeZoneInfo Tz = FindZone();

    private static TimeZoneInfo FindZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila"); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("Singapore Standard Time"); } // UTC+8 fallback
    }

    public static DateTime ToManila(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tz);

    // Midnight (start of today in Manila), expressed in UTC
    public static DateTime TodayStartUtc() =>
        TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(ToManila(DateTime.UtcNow).Date, DateTimeKind.Unspecified), Tz);

    // The next Manila midnight after the given moment, expressed in UTC
    public static DateTime EndOfDayUtc(DateTime utc) =>
        TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(ToManila(utc).Date.AddDays(1), DateTimeKind.Unspecified), Tz);

    // Converts a Manila wall-clock time (what the user typed) to UTC
    public static DateTime ToUtc(DateTime manilaLocal) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(manilaLocal, DateTimeKind.Unspecified), Tz);
}

public static class TimeClock
{
    public static readonly string[] Statuses =
        { "Working", "Break", "Lunch", "Team meeting", "Training", "Other" };

    // These don't count toward "worked today"
    public static readonly string[] Unpaid = { "Break", "Lunch" };

    // Closes entries someone forgot to end: they stop at midnight of the day they started
    public static async Task CloseStaleAsync(ApplicationDbContext db, int businessId)
    {
        var cutoff = ManilaTime.TodayStartUtc();
        var stale = await db.TimeEntries
            .Where(t => t.BusinessId == businessId && t.EndTimeUtc == null && t.StartTimeUtc < cutoff)
            .ToListAsync();
        if (stale.Count == 0) return;

        foreach (var t in stale) t.EndTimeUtc = ManilaTime.EndOfDayUtc(t.StartTimeUtc);
        await db.SaveChangesAsync();
    }
}