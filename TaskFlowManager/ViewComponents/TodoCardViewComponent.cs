using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.ViewComponents;

public class TodoCardViewComponent : ViewComponent
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public TodoCardViewComponent(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var me = await _userManager.GetUserAsync(UserClaimsPrincipal);
        if (me?.BusinessId == null) return Content(string.Empty);

        var roles = await _userManager.GetRolesAsync(me);
        int myRank = roles.Select(AppRoles.Rank).DefaultIfEmpty(1).Max();

        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;
        var tomorrow = today.AddDays(1);

        var mine = _db.Tasks.Where(t => t.BusinessId == me.BusinessId
                                        && t.AssignedToId == me.Id
                                        && t.Status != TaskOptions.Done);

        int open = await mine.CountAsync();

        // Today's work: due today or overdue, most urgent first
        var due = await mine
            .Where(t => t.DueDate < tomorrow)
            .OrderBy(t => t.DueDate)
            .ThenBy(t => t.Priority == "High" ? 0 : t.Priority == "Medium" ? 1 : 2)
            .Take(6)
            .ToListAsync();

        var noRanks = new Dictionary<string, int>();   // not needed: these are all my own tasks
        return View(new TodoCardViewModel
        {
            OpenCount = open,
            Items = due.Select(t => TaskRules.ToRow(t, me.Id, myRank, noRanks, today)).ToList()
        });
    }
}