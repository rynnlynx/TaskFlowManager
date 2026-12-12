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
public class UpdatesController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public UpdatesController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    private async Task<string> TopRoleAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;
    }

    // Audiences a poster may choose: roles strictly below their own rank, highest first
    private static List<AudienceOption> OptionsFor(int myRank) =>
        Enumerable.Range(1, Math.Max(0, myRank - 1)).Reverse()
            .Select(r => new AudienceOption { Rank = r, Label = AppRoles.AudienceLabel(r) })
            .ToList();

    // ---------- Read ----------
    public async Task<IActionResult> Index()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();
        var role = await TopRoleAsync(me);

        return View(new UpdatesIndexViewModel
        {
            CanPost = AppRoles.CanPost(role),
            Items = await UpdateFeed.LoadAsync(_db, _userManager, me, role)
        });
    }

    // ---------- Create ----------
    [HttpGet]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Create()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        var options = OptionsFor(AppRoles.Rank(await TopRoleAsync(me)));
        return View(new UpdateFormViewModel
        {
            Options = options,
            AudienceRank = options.FirstOrDefault()?.Rank ?? 1
        });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Create(UpdateFormViewModel vm)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        vm.Options = OptionsFor(AppRoles.Rank(await TopRoleAsync(me)));
        if (!vm.Options.Any(o => o.Rank == vm.AudienceRank))
            ModelState.AddModelError(nameof(vm.AudienceRank), "Pick who should see this update.");
        if (!ModelState.IsValid) return View(vm);

        _db.Announcements.Add(new Announcement
        {
            Title = vm.Title.Trim(),
            Body = vm.Body.Trim(),
            AudienceRank = vm.AudienceRank,
            BusinessId = me.BusinessId.Value,
            AuthorId = me.Id,
            CreatedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        TempData["Message"] = "Update posted.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Update (author only) ----------
    private async Task<(Announcement? Item, ApplicationUser? Me, IActionResult? Fail)> LoadOwnAsync(int id)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return (null, null, Forbid());

        var item = await _db.Announcements
            .FirstOrDefaultAsync(a => a.Id == id && a.BusinessId == me.BusinessId);
        if (item == null) return (null, null, NotFound());
        if (item.AuthorId != me.Id) return (null, null, Forbid());

        return (item, me, null);
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Edit(int id)
    {
        var (item, me, fail) = await LoadOwnAsync(id);
        if (fail != null) return fail;

        var options = OptionsFor(AppRoles.Rank(await TopRoleAsync(me!)));
        return View(new UpdateFormViewModel
        {
            Id = item!.Id,
            Title = item.Title,
            Body = item.Body,
            Options = options,
            // If the poster's rank dropped since posting, fall back to their top choice
            AudienceRank = options.Any(o => o.Rank == item.AudienceRank)
                ? item.AudienceRank
                : options.FirstOrDefault()?.Rank ?? 1
        });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Edit(UpdateFormViewModel vm)
    {
        var (item, me, fail) = await LoadOwnAsync(vm.Id);
        if (fail != null) return fail;

        vm.Options = OptionsFor(AppRoles.Rank(await TopRoleAsync(me!)));
        if (!vm.Options.Any(o => o.Rank == vm.AudienceRank))
            ModelState.AddModelError(nameof(vm.AudienceRank), "Pick who should see this update.");
        if (!ModelState.IsValid) return View(vm);

        item!.Title = vm.Title.Trim();
        item.Body = vm.Body.Trim();
        item.AudienceRank = vm.AudienceRank;
        item.EditedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Message"] = "Update saved.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Delete ----------
    [HttpPost]
    [Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Delete(int id)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        var item = await _db.Announcements
            .Include(a => a.Author)
            .FirstOrDefaultAsync(a => a.Id == id && a.BusinessId == me.BusinessId);
        if (item == null) return NotFound();

        int myRank = AppRoles.Rank(await TopRoleAsync(me));
        bool isAuthor = item.AuthorId == me.Id;
        bool moderator = myRank >= AppRoles.Rank(AppRoles.CoOwner)
                         && myRank > AppRoles.Rank(await TopRoleAsync(item.Author!));

        if (!isAuthor && !moderator) return Forbid();

        _db.Announcements.Remove(item);
        await _db.SaveChangesAsync();

        TempData["Message"] = "Update deleted.";
        return RedirectToAction(nameof(Index));
    }
}