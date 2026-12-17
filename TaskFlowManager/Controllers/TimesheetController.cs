using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Controllers;

[Authorize(Roles = AppRoles.TeamAccess)]
[AutoValidateAntiforgeryToken]
public class TimesheetController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public TimesheetController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    private async Task<string> TopRoleAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;
    }

    private static DateTime ParseDay(string? s) =>
        DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.Date
            : ManilaTime.ToManila(DateTime.UtcNow).Date;

    private static string Hm(double seconds)
    {
        int s = (int)Math.Max(0, seconds);
        return $"{s / 3600}h {s % 3600 / 60}m";
    }

    // ---------- Read-only overview + entries for one day ----------
    public async Task<IActionResult> Index(string? date)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();
        int bid = me.BusinessId.Value;
        int myRank = AppRoles.Rank(await TopRoleAsync(me));

        await TimeClock.CloseStaleAsync(_db, bid);

        var day = ParseDay(date);
        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;
        var dayStart = ManilaTime.ToUtc(day);
        var dayEnd = ManilaTime.ToUtc(day.AddDays(1));
        var now = DateTime.UtcNow;

        var users = await _userManager.Users
            .Where(u => u.BusinessId == bid)
            .OrderBy(u => u.FullName)
            .ToListAsync();
        var userById = users.ToDictionary(u => u.Id);

        var roleByUser = new Dictionary<string, string>();
        foreach (var u in users) roleByUser[u.Id] = await TopRoleAsync(u);

        var entries = await _db.TimeEntries
            .Include(t => t.EditedBy)
            .Where(t => t.BusinessId == bid
                        && t.StartTimeUtc < dayEnd
                        && (t.EndTimeUtc == null || t.EndTimeUtc > dayStart))
            .OrderBy(t => t.StartTimeUtc)
            .ToListAsync();

        var openByUser = (await _db.TimeEntries
                .Where(t => t.BusinessId == bid && t.EndTimeUtc == null)
                .ToListAsync())
            .GroupBy(t => t.UserId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.StartTimeUtc).First());

        // Paid seconds on the selected day (Break and Lunch excluded), clipped to that day
        double Worked(string userId) => entries
            .Where(e => e.UserId == userId && !TimeClock.Unpaid.Contains(e.Status))
            .Sum(e =>
            {
                var s = e.StartTimeUtc > dayStart ? e.StartTimeUtc : dayStart;
                var en = e.EndTimeUtc ?? now;
                if (en > dayEnd) en = dayEnd;
                return Math.Max(0, (en - s).TotalSeconds);
            });

        // Section 1: everyone who can clock, no hierarchy filter
        var live = new List<LiveStatusRow>();
        foreach (var u in users)
        {
            var r = roleByUser[u.Id];
            if (!AppRoles.CanClock(r)) continue;

            openByUser.TryGetValue(u.Id, out var open);
            live.Add(new LiveStatusRow
            {
                Name = u.FullName,
                Role = r,
                UserId = u.Id,
                RoleDisplay = AppRoles.Display(r),
                Status = open?.Status ?? "Offline",
                Since = open == null ? "" : ManilaTime.ToManila(open.StartTimeUtc).ToString("h:mm tt"),
                WorkedText = Hm(Worked(u.Id))
            });
        }
        live = live.OrderBy(x => x.Status == "Offline").ThenBy(x => x.Name).ToList();

        // Section 2: the day's entries, Edit only for people below me
        var rows = new List<TimesheetEntryRow>();
        foreach (var e in entries)
        {
            if (!userById.TryGetValue(e.UserId, out var person)) continue;
            var r = roleByUser[e.UserId];

            rows.Add(new TimesheetEntryRow
            {
                Id = e.Id,
                Name = person.FullName,
                Role = r,
                UserId = e.UserId,
                RoleDisplay = AppRoles.Display(r),
                Status = e.Status,
                StartText = ManilaTime.ToManila(e.StartTimeUtc).ToString("h:mm tt"),
                EndText = e.EndTimeUtc == null ? "On the clock" : ManilaTime.ToManila(e.EndTimeUtc.Value).ToString("h:mm tt"),
                DurationText = Hm(((e.EndTimeUtc ?? now) - e.StartTimeUtc).TotalSeconds),
                EditedText = e.EditedBy != null && e.EditedAtUtc.HasValue
                    ? $"{e.EditedBy.FullName}, {ManilaTime.ToManila(e.EditedAtUtc.Value):MMM d h:mm tt}"
                    : null,
                CanEdit = myRank > AppRoles.Rank(r)
            });
        }
        rows = rows.OrderBy(x => x.Name).ThenBy(x => x.StartText.Length).ToList();

        return View(new TimesheetIndexViewModel
        {
            DateValue = day.ToString("yyyy-MM-dd"),
            TodayValue = today.ToString("yyyy-MM-dd"),
            DateLabel = day.ToString("dddd, MMMM d, yyyy"),
            PrevDate = day.AddDays(-1).ToString("yyyy-MM-dd"),
            NextDate = day.AddDays(1).ToString("yyyy-MM-dd"),
            IsToday = day >= today,
            OnlineCount = live.Count(x => x.Status != "Offline"),
            Live = live,
            Entries = rows
        });
    }

    // ---------- Editing (follows the hierarchy) ----------

    // Loads the entry only if it is in my business AND I outrank its owner.
    // Outranking also rules out editing my own entries.
    private async Task<(TimeEntry? Entry, ApplicationUser? Me, IActionResult? Fail)> LoadEditableAsync(int id)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return (null, null, Forbid());

        var entry = await _db.TimeEntries
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == id && t.BusinessId == me.BusinessId);
        if (entry?.User == null) return (null, null, NotFound());

        int myRank = AppRoles.Rank(await TopRoleAsync(me));
        int targetRank = AppRoles.Rank(await TopRoleAsync(entry.User));
        if (myRank <= targetRank) return (null, null, Forbid());

        return (entry, me, null);
    }

    private static DateTime TrimToMinute(DateTime d) =>
        new DateTime(d.Year, d.Month, d.Day, d.Hour, d.Minute, 0);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, string? date)
    {
        var (entry, _, fail) = await LoadEditableAsync(id);
        if (fail != null) return fail;

        var start = ManilaTime.ToManila(entry!.StartTimeUtc);
        return View(new EditTimeEntryViewModel
        {
            Id = entry.Id,
            Date = date ?? start.ToString("yyyy-MM-dd"),
            PersonName = entry.User!.FullName,
            Status = entry.Status,
            StartLocal = TrimToMinute(start),
            EndLocal = entry.EndTimeUtc.HasValue ? TrimToMinute(ManilaTime.ToManila(entry.EndTimeUtc.Value)) : null,
            Statuses = TimeClock.Statuses.ToList()
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(EditTimeEntryViewModel vm)
    {
        var (entry, me, fail) = await LoadEditableAsync(vm.Id);
        if (fail != null) return fail;

        vm.Statuses = TimeClock.Statuses.ToList();
        vm.PersonName = entry!.User!.FullName;

        if (!TimeClock.Statuses.Contains(vm.Status))
            ModelState.AddModelError(nameof(vm.Status), "Pick a valid status.");
        if (!ModelState.IsValid) return View(vm);

        var now = DateTime.UtcNow;
        var startUtc = ManilaTime.ToUtc(vm.StartLocal);
        DateTime? endUtc = vm.EndLocal.HasValue ? ManilaTime.ToUtc(vm.EndLocal.Value) : null;

        if (startUtc > now)
            ModelState.AddModelError(nameof(vm.StartLocal), "Start time can't be in the future.");

        if (endUtc.HasValue)
        {
            if (endUtc <= startUtc)
                ModelState.AddModelError(nameof(vm.EndLocal), "End time must be after the start time.");
            else if (endUtc > now)
                ModelState.AddModelError(nameof(vm.EndLocal), "End time can't be in the future.");
        }
        else
        {
            if (startUtc < ManilaTime.TodayStartUtc())
                ModelState.AddModelError(nameof(vm.EndLocal), "Add an end time. Entries from earlier days can't stay open.");

            bool otherOpen = await _db.TimeEntries.AnyAsync(t =>
                t.UserId == entry.UserId && t.Id != entry.Id && t.EndTimeUtc == null);
            if (otherOpen)
                ModelState.AddModelError(string.Empty, "This person already has another entry that is still open.");
        }

        if (ModelState.IsValid)
        {
            var effectiveEnd = endUtc ?? DateTime.MaxValue;
            bool overlaps = await _db.TimeEntries.AnyAsync(t =>
                t.UserId == entry.UserId && t.Id != entry.Id
                && t.StartTimeUtc < effectiveEnd
                && (t.EndTimeUtc == null || t.EndTimeUtc > startUtc));
            if (overlaps)
                ModelState.AddModelError(string.Empty,
                    "These times overlap another entry for this person. Adjust the neighboring entry first.");
        }

        if (!ModelState.IsValid) return View(vm);

        entry.Status = vm.Status;
        entry.StartTimeUtc = startUtc;
        entry.EndTimeUtc = endUtc;
        entry.EditedById = me!.Id;
        entry.EditedAtUtc = now;
        await _db.SaveChangesAsync();

        TempData["Message"] = $"{entry.User.FullName}'s entry was updated.";
        return RedirectToAction(nameof(Index), new { date = ParseDay(vm.Date).ToString("yyyy-MM-dd") });
    }
}