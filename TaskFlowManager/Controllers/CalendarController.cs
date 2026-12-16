using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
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
            return RedirectToHome(vm.ReturnDate);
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
        return RedirectToHome(vm.ReturnDate == default ? vm.StartTime.Date : vm.ReturnDate);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Delete(int id, DateTime returnDate)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        var item = await _db.CalendarEvents
            .FirstOrDefaultAsync(e => e.Id == id && e.BusinessId == me.BusinessId);
        if (item == null) return NotFound();

        _db.CalendarEvents.Remove(item);
        await _db.SaveChangesAsync();
        TempData["CalendarMessage"] = "Event deleted.";
        return RedirectToHome(returnDate);
    }

    private IActionResult RedirectToHome(DateTime date)
    {
        var calendarDate = date == default ? DateTime.Today : date.Date;
        return RedirectToAction("Index", "Home", new { calendarDate = calendarDate.ToString("yyyy-MM-dd") });
    }
}
