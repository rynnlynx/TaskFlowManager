using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Models;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Controllers;

// Every signed-in user (any role) can see their own profile, and only their own.
[Authorize]
public class ProfileController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public ProfileController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        // Highest role, same approach as TeamController
        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;

        string? businessName = null;
        if (user.BusinessId != null)
        {
            businessName = await _db.Businesses
                .Where(b => b.Id == user.BusinessId)
                .Select(b => b.Name)
                .FirstOrDefaultAsync();
        }

        return View(new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? "",
            UserName = user.UserName ?? "",
            PhoneNumber = user.PhoneNumber,
            Role = role,
            RoleDisplay = AppRoles.Display(role),
            BusinessName = businessName
        });
    }
}
