using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.ViewComponents;

public class ClockCardViewComponent : ViewComponent
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public ClockCardViewComponent(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var me = await _userManager.GetUserAsync(UserClaimsPrincipal);
        if (me?.BusinessId == null) return Content(string.Empty);
        int bid = me.BusinessId.Value;

        var roles = await _userManager.GetRolesAsync(me);
        var role = roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;

        await TimeClock.CloseStaleAsync(_db, bid);

        var vm = new ClockCardViewModel
        {
            CanClock = AppRoles.CanClock(role),
            Statuses = TimeClock.Statuses.ToList()
        };

        if (vm.CanClock)
        {
            var open = await _db.TimeEntries
                .Where(t => t.UserId == me.Id && t.EndTimeUtc == null)
                .OrderByDescending(t => t.StartTimeUtc)
                .FirstOrDefaultAsync();

            if (open != null)
            {
                vm.ClockedIn = true;
                vm.Status = open.Status;
                vm.SinceText = ManilaTime.ToManila(open.StartTimeUtc).ToString("h:mm tt");
                vm.IsCounting = !TimeClock.Unpaid.Contains(open.Status);
            }

            // Time worked today (Manila day), not counting Break and Lunch
            var dayStart = ManilaTime.TodayStartUtc();
            var now = DateTime.UtcNow;
            var today = await _db.TimeEntries
                .Where(t => t.UserId == me.Id && t.StartTimeUtc >= dayStart)
                .ToListAsync();

            vm.WorkedSeconds = (int)today
                .Where(t => !TimeClock.Unpaid.Contains(t.Status))
                .Sum(t => ((t.EndTimeUtc ?? now) - t.StartTimeUtc).TotalSeconds);
        }
        else
        {
            // Owner / Co-Owner: who is on the clock right now
            var users = await _userManager.Users
                .Where(u => u.BusinessId == bid)
                .OrderBy(u => u.FullName)
                .ToListAsync();

            var openByUser = (await _db.TimeEntries
                    .Where(t => t.BusinessId == bid && t.EndTimeUtc == null)
                    .ToListAsync())
                .GroupBy(t => t.UserId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.StartTimeUtc).First());

            foreach (var u in users)
            {
                var r = (await _userManager.GetRolesAsync(u))
                    .OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;
                if (!AppRoles.CanClock(r)) continue;   // skip owners

                openByUser.TryGetValue(u.Id, out var entry);
                vm.Team.Add(new ClockTeamRow
                {
                    Name = u.FullName,
                    UserId = u.Id,
                    RoleDisplay = AppRoles.Display(r),
                    Status = entry?.Status ?? "Offline",
                    Since = entry == null ? "" : ManilaTime.ToManila(entry.StartTimeUtc).ToString("h:mm tt")
                });
            }

            vm.Team = vm.Team.OrderBy(t => t.Status == "Offline").ThenBy(t => t.Name).ToList();
            vm.OnlineCount = vm.Team.Count(t => t.Status != "Offline");
        }

        return View(vm);
    }
}