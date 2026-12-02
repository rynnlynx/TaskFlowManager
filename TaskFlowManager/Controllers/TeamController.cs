using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Controllers;

[Authorize(Roles = AppRoles.TeamAccess)]
public class TeamController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public TeamController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    // A person's highest role (in case they somehow hold more than one)
    private async Task<string> GetTopRoleAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;
    }

    public async Task<IActionResult> Index()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        var business = await _db.Businesses.FindAsync(me.BusinessId);
        if (business == null) return NotFound();

        int myRank = AppRoles.Rank(await GetTopRoleAsync(me));
        bool canManage = myRank >= AppRoles.Rank(AppRoles.CoOwner);

        var users = await _userManager.Users
            .Where(u => u.BusinessId == me.BusinessId)
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var members = new List<TeamMemberViewModel>();
        foreach (var u in users)
        {
            var role = await GetTopRoleAsync(u);
            int rank = AppRoles.Rank(role);

            // Only people below me can be changed, and only to roles below me
            var assignable = new List<string>();
            if (canManage && rank < myRank)
                assignable = AppRoles.All.Where(r => AppRoles.Rank(r) < myRank).ToList();

            members.Add(new TeamMemberViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? "",
                Role = role,
                RoleDisplay = AppRoles.Display(role),
                PromoteOptions = assignable.Where(r => AppRoles.Rank(r) > rank).ToList(),
                DemoteOptions = assignable.Where(r => AppRoles.Rank(r) < rank).ToList()
            });
        }

        return View(new TeamIndexViewModel
        {
            BusinessName = business.Name,
            InviteCode = business.InviteCode,
            CanManageRoles = canManage,
            Members = members
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.RoleAdmins)]
    public async Task<IActionResult> ChangeRole(string id, string newRole)
    {
        // The Owner role can never be assigned
        if (!AppRoles.All.Contains(newRole) || newRole == AppRoles.Owner) return BadRequest();

        var me = await _userManager.GetUserAsync(User);
        var target = await _userManager.FindByIdAsync(id);

        // Same business only
        if (me == null || target == null || target.BusinessId != me.BusinessId) return NotFound();

        int myRank = AppRoles.Rank(await GetTopRoleAsync(me));
        int targetRank = AppRoles.Rank(await GetTopRoleAsync(target));

        // Must outrank the target AND the new role
        if (targetRank >= myRank || AppRoles.Rank(newRole) >= myRank) return Forbid();

        // Remove only the roles they actually have, then add the new one
        var current = await _userManager.GetRolesAsync(target);
        await _userManager.RemoveFromRolesAsync(target, current);
        await _userManager.AddToRoleAsync(target, newRole);
        await _userManager.UpdateSecurityStampAsync(target);

        TempData["Message"] = $"{target.FullName} is now a {AppRoles.Display(newRole)}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.RoleAdmins)]
    public async Task<IActionResult> RegenerateCode()
    {
        var me = await _userManager.GetUserAsync(User);
        var business = await _db.Businesses.FindAsync(me?.BusinessId);
        if (business == null) return NotFound();

        business.InviteCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        await _db.SaveChangesAsync();

        TempData["Message"] = "A new invite code has been generated.";
        return RedirectToAction(nameof(Index));
    }
}