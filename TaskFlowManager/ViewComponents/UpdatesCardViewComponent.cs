using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;

namespace TaskFlowManager.ViewComponents;

public class UpdatesCardViewComponent : ViewComponent
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public UpdatesCardViewComponent(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var me = await _userManager.GetUserAsync(UserClaimsPrincipal);
        if (me?.BusinessId == null) return Content(string.Empty);

        var roles = await _userManager.GetRolesAsync(me);
        var role = roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;

        return View(await UpdateFeed.LoadAsync(_db, _userManager, me, role, take: 3));
    }
}