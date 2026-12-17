using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public class CalendarController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public CalendarController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    // ---------- The Calendar page: big calendar + list of upcoming events ----------
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var me = await _userManager.GetUserAsync(User);
        var today = ManilaTime.ToManila(DateTime.UtcNow);
        if (me?.BusinessId == null)
            return View(new CalendarPageViewModel { HasBusiness = false, Today = today.Date });

        var roles = await _userManager.GetRolesAsync(me);
        int rank = roles.Select(AppRoles.Rank).DefaultIfEmpty(1).Max();

        // Events are stored as Manila wall-clock time, so compare against Manila "now"
        var upcoming = await _db.CalendarEvents
            .Where(e => e.BusinessId == me.BusinessId && e.EndTime >= today)
            .OrderBy(e => e.StartTime)
            .Take(100)
            .Select(e => new CalendarEventItemViewModel
            {
                Id = e.Id,
                Title = e.Title,
                StartTime = e.StartTime,
                EndTime = e.EndTime,
                Notes = e.Notes
            })
            .ToListAsync();

        return View(new CalendarPageViewModel
        {
            CanManageEvents = rank >= AppRoles.Rank(AppRoles.Supervisor),
            Today = today.Date,
            Upcoming = upcoming
        });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Save(CalendarEventFormViewModel vm)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        if (vm.EndTime <= vm.StartTime)
            ModelState.AddModelError(nameof(vm.EndTime), "The end time must be later than the start time.");

        if (!ModelState.IsValid)
        {
            TempData["CalendarMessage"] = "Please enter a title and a valid start and end time.";
            return RedirectBack(vm.ReturnTo, vm.ReturnDate);
        }

        CalendarEvent item;
        if (vm.Id > 0)
        {
            var existing = await _db.CalendarEvents
                .FirstOrDefaultAsync(e => e.Id == vm.Id && e.BusinessId == me.BusinessId);
            if (existing == null) return NotFound();
            item = existing;
        }
        else
        {
            item = new CalendarEvent { BusinessId = me.BusinessId.Value };
            _db.CalendarEvents.Add(item);
        }

        item.Title = vm.Title.Trim();
        item.StartTime = DateTime.SpecifyKind(vm.StartTime, DateTimeKind.Unspecified);
        item.EndTime = DateTime.SpecifyKind(vm.EndTime, DateTimeKind.Unspecified);
        item.Notes = string.IsNullOrWhiteSpace(vm.Notes) ? null : vm.Notes.Trim();

        await _db.SaveChangesAsync();
        TempData["CalendarMessage"] = vm.Id > 0 ? "Event updated." : "Event added to the calendar.";
        return RedirectBack(vm.ReturnTo, vm.ReturnDate == default ? vm.StartTime.Date : vm.ReturnDate);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Delete(int id, DateTime returnDate, string? returnTo)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        var item = await _db.CalendarEvents
            .FirstOrDefaultAsync(e => e.Id == id && e.BusinessId == me.BusinessId);
        if (item == null) return NotFound();

        _db.CalendarEvents.Remove(item);
        await _db.SaveChangesAsync();
        TempData["CalendarMessage"] = "Event deleted.";
        return RedirectBack(returnTo, returnDate);
    }

    // Go back to whichever page the person started from
    private IActionResult RedirectBack(string? returnTo, DateTime date)
    {
        var calendarDate = (date == default ? DateTime.Today : date.Date).ToString("yyyy-MM-dd");
        return returnTo == "Calendar"
            ? RedirectToAction("Index", "Calendar", new { calendarDate })
            : RedirectToAction("Index", "Home", new { calendarDate });
    }
}
