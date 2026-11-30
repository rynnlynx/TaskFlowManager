using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Controllers;

[Authorize(Roles = "Owner,Manager")]
public class TeamController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public TeamController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        var business = await _db.Businesses.FindAsync(me.BusinessId);
        if (business == null) return NotFound();

        // Only members of MY business
        var users = await _userManager.Users
            .Where(u => u.BusinessId == me.BusinessId)
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var members = new List<TeamMemberViewModel>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            members.Add(new TeamMemberViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? "",
                Role = roles.FirstOrDefault() ?? "Employee"
            });
        }

        return View(new TeamIndexViewModel
        {
            BusinessName = business.Name,
            InviteCode = business.InviteCode,
            Members = members
        });
    }

    // Owner only: switch a person between Employee and Manager
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> ChangeRole(string id, string newRole)
    {
        if (newRole != "Manager" && newRole != "Employee") return BadRequest();

        var me = await _userManager.GetUserAsync(User);
        var target = await _userManager.FindByIdAsync(id);

        // Block cross-business edits and changes to the Owner
        if (me == null || target == null || target.BusinessId != me.BusinessId) return NotFound();
        if (await _userManager.IsInRoleAsync(target, "Owner")) return BadRequest();

        await _userManager.RemoveFromRolesAsync(target, new[] { "Manager", "Employee" });
        await _userManager.AddToRoleAsync(target, newRole);
        await _userManager.UpdateSecurityStampAsync(target); // forces their login cookie to refresh

        TempData["Message"] = $"{target.FullName} is now a {newRole}.";
        return RedirectToAction(nameof(Index));
    }

    // Owner only: replace the invite code (e.g., if it was shared by mistake)
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "Owner")]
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