using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;

namespace TaskFlowManager.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public class ClockController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public ClockController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    // Returns the user only if they belong to a business AND their role is allowed to clock
    private async Task<ApplicationUser?> GetClockUserAsync()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return null;

        var roles = await _userManager.GetRolesAsync(me);
        var role = roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;
        return AppRoles.CanClock(role) ? me : null;
    }

    private IActionResult Back() => RedirectToAction("Index", "Home");

    [HttpPost]
    public async Task<IActionResult> ClockIn(string status = "Working")
    {
        var me = await GetClockUserAsync();
        if (me == null) return Forbid();
        if (!TimeClock.Statuses.Contains(status)) status = "Working";

        await TimeClock.CloseStaleAsync(_db, me.BusinessId!.Value);

        bool alreadyIn = await _db.TimeEntries.AnyAsync(t => t.UserId == me.Id && t.EndTimeUtc == null);
        if (alreadyIn)
        {
            TempData["ClockMessage"] = "You're already clocked in.";
            return Back();
        }

        _db.TimeEntries.Add(new TimeEntry
        {
            UserId = me.Id,
            BusinessId = me.BusinessId!.Value,
            Status = status,
            StartTimeUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Back();
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(string status)
    {
        var me = await GetClockUserAsync();
        if (me == null) return Forbid();
        if (!TimeClock.Statuses.Contains(status)) return BadRequest();

        await TimeClock.CloseStaleAsync(_db, me.BusinessId!.Value);

        var open = await _db.TimeEntries
            .FirstOrDefaultAsync(t => t.UserId == me.Id && t.EndTimeUtc == null);
        if (open == null)
        {
            TempData["ClockMessage"] = "Clock in first.";
            return Back();
        }

        if (open.Status != status)
        {
            var now = DateTime.UtcNow;
            open.EndTimeUtc = now;
            _db.TimeEntries.Add(new TimeEntry
            {
                UserId = me.Id,
                BusinessId = me.BusinessId!.Value,
                Status = status,
                StartTimeUtc = now
            });
            await _db.SaveChangesAsync();
        }
        return Back();
    }

    [HttpPost]
    public async Task<IActionResult> ClockOut()
    {
        var me = await GetClockUserAsync();
        if (me == null) return Forbid();

        var open = await _db.TimeEntries
            .FirstOrDefaultAsync(t => t.UserId == me.Id && t.EndTimeUtc == null);
        if (open == null)
        {
            TempData["ClockMessage"] = "You're not clocked in.";
            return Back();
        }

        open.EndTimeUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Back();
    }
}
