using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.ViewComponents;

public class CalendarCardViewComponent : ViewComponent
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public CalendarCardViewComponent(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync(string mode = "compact")
    {
        var me = await _userManager.GetUserAsync(UserClaimsPrincipal);
        if (me?.BusinessId == null) return Content(string.Empty);

        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;
        var initialDate = today;
        var requestedDate = HttpContext.Request.Query["calendarDate"].ToString();
        if (DateTime.TryParseExact(requestedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsedDate))
        {
            initialDate = parsedDate.Date;
        }

        var roles = await _userManager.GetRolesAsync(me);
        int rank = roles.Select(AppRoles.Rank).DefaultIfEmpty(1).Max();
        bool canManageEvents = rank >= AppRoles.Rank(AppRoles.Supervisor);

        // Calendar navigation can move across the full history of this business.
        var events = await _db.CalendarEvents
            .Where(e => e.BusinessId == me.BusinessId)
            .OrderBy(e => e.StartTime)
            .Select(e => new CalendarEventItemViewModel
            {
                Id = e.Id,
                Title = e.Title,
                StartTime = e.StartTime,
                EndTime = e.EndTime,
                Notes = e.Notes
            })
            .ToListAsync();

        var taskQuery = _db.Tasks
            .Where(t => t.BusinessId == me.BusinessId);

        // Employees see tasks they are involved in; supervisors and above see the team schedule.
        if (!canManageEvents)
            taskQuery = taskQuery.Where(t => t.AssignedToId == me.Id || t.CreatedById == me.Id);

        var tasks = await taskQuery
            .Include(t => t.AssignedTo)
            .OrderBy(t => t.DueDate)
            .Select(t => new CalendarTaskItemViewModel
            {
                Id = t.Id,
                Title = t.Title,
                DueDate = t.DueDate,
                Priority = t.Priority,
                Status = t.Status,
                AssignedTo = t.AssignedTo == null ? "Unassigned" : t.AssignedTo.FullName
            })
            .ToListAsync();

        return View(new CalendarCardViewModel
        {
            Mode = mode == "full" ? "full" : "compact",
            Today = today,
            InitialDate = initialDate,
            CanManageEvents = canManageEvents,
            Events = events,
            Tasks = tasks
        });
    }
}
