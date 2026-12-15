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
public class TasksController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;
    private readonly TaskFileStore _files;

    public TasksController(UserManager<ApplicationUser> userManager,
        ApplicationDbContext db, TaskFileStore files)
    {
        _userManager = userManager;
        _db = db;
        _files = files;
    }


    private async Task<int> MyRankAsync(ApplicationUser me)
    {
        var roles = await _userManager.GetRolesAsync(me);
        return roles.Select(AppRoles.Rank).DefaultIfEmpty(1).Max();
    }

    // Me, plus anyone ranked below me (and the current assignee when editing, so it isn't lost)
    private async Task<List<AssigneeOption>> AssigneesAsync(ApplicationUser me, int myRank, string? keepId)
    {
        int bid = me.BusinessId!.Value;
        var ranks = await TaskRules.RankMapAsync(_userManager, bid);
        var users = await _userManager.Users.Where(u => u.BusinessId == bid)
            .OrderBy(u => u.FullName).ToListAsync();

        return users
            .Where(u => u.Id == me.Id || u.Id == keepId || ranks.GetValueOrDefault(u.Id, 1) < myRank)
            .Select(u => new AssigneeOption
            {
                Id = u.Id,
                Label = u.Id == me.Id ? u.FullName + " (you)" : u.FullName
            })
            .ToList();
    }

    private void Validate(TaskFormViewModel vm)
    {
        if (!TaskOptions.Statuses.Contains(vm.Status))
            ModelState.AddModelError(nameof(vm.Status), "Pick a valid status.");
        if (!TaskOptions.Priorities.Contains(vm.Priority))
            ModelState.AddModelError(nameof(vm.Priority), "Pick a valid priority.");
        if (!string.IsNullOrEmpty(vm.AssignedToId) && !vm.Assignees.Any(a => a.Id == vm.AssignedToId))
            ModelState.AddModelError(nameof(vm.AssignedToId), "You can only assign tasks to yourself or people ranked below you.");
    }

    // ---------- Read ----------
    public async Task<IActionResult> Index(string? scope, string? status, string? sort)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();
        int bid = me.BusinessId.Value;
        int myRank = await MyRankAsync(me);
        bool isLead = myRank >= AppRoles.Rank(AppRoles.Supervisor);

        scope = isLead && scope == "team" ? "team" : "mine";
        sort = sort is "priority" or "status" ? sort : "due";

        var scoped = _db.Tasks.Where(t => t.BusinessId == bid);
        if (scope == "mine") scoped = scoped.Where(t => t.AssignedToId == me.Id);

        var counts = await scoped.GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, N = g.Count() }).ToListAsync();

        var filtered = scoped;
        if (status != null && TaskOptions.Statuses.Contains(status))
            filtered = filtered.Where(t => t.Status == status);
        else
            status = null;

        IOrderedQueryable<TaskItem> ordered = sort switch
        {
            "priority" => filtered
                .OrderBy(t => t.Priority == "High" ? 0 : t.Priority == "Medium" ? 1 : 2)
                .ThenBy(t => t.DueDate),
            "status" => filtered
                .OrderBy(t => t.Status == "To Do" ? 0 : t.Status == "In Progress" ? 1 : 2)
                .ThenBy(t => t.DueDate),
            _ => filtered
                .OrderBy(t => t.Status == "Done" ? 1 : 0)
                .ThenBy(t => t.DueDate)
        };

        var items = await ordered.Include(t => t.AssignedTo).ToListAsync();
        var ranks = await TaskRules.RankMapAsync(_userManager, bid);
        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;

        return View(new TasksIndexViewModel
        {
            Scope = scope,
            Status = status,
            Sort = sort,
            IsLead = isLead,
            Total = counts.Sum(c => c.N),
            Counts = counts.ToDictionary(c => c.Status, c => c.N),
            Rows = items.Select(t => TaskRules.ToRow(t, me.Id, myRank, ranks, today)).ToList()
        });
    }

    // ---------- Create ----------
    [HttpGet, Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Create()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        return View(new TaskFormViewModel
        {
            DueDate = ManilaTime.ToManila(DateTime.UtcNow).Date,
            Assignees = await AssigneesAsync(me, await MyRankAsync(me), null)
        });
    }

    [HttpPost, Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Create(TaskFormViewModel vm)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();

        vm.Assignees = await AssigneesAsync(me, await MyRankAsync(me), null);
        Validate(vm);
        if (!ModelState.IsValid) return View(vm);

        _db.Tasks.Add(new TaskItem
        {
            Title = vm.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim(),
            DueDate = vm.DueDate.Date,
            Priority = vm.Priority,
            Status = vm.Status,
            AssignedToId = vm.AssignedToId,
            CreatedById = me.Id,
            BusinessId = me.BusinessId.Value
        });
        await _db.SaveChangesAsync();

        TempData["Message"] = "Task created.";
        return RedirectToAction(nameof(Index), new { scope = "team" });
    }

    // ---------- Update ----------
    private async Task<(TaskItem? Item, ApplicationUser? Me, int Rank, IActionResult? Fail)> LoadManageableAsync(int id)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return (null, null, 0, Forbid());

        var item = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.BusinessId == me.BusinessId);
        if (item == null) return (null, null, 0, NotFound());

        int myRank = await MyRankAsync(me);
        var ranks = await TaskRules.RankMapAsync(_userManager, me.BusinessId.Value);
        if (!TaskRules.CanManage(me.Id, myRank, item, ranks)) return (null, null, 0, Forbid());

        return (item, me, myRank, null);
    }

    [HttpGet, Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Edit(int id)
    {
        var (item, me, myRank, fail) = await LoadManageableAsync(id);
        if (fail != null) return fail;

        return View(new TaskFormViewModel
        {
            Id = item!.Id,
            Title = item.Title,
            Description = item.Description,
            DueDate = item.DueDate.Date,
            Priority = item.Priority,
            Status = item.Status,
            AssignedToId = item.AssignedToId,
            Assignees = await AssigneesAsync(me!, myRank, item.AssignedToId)
        });
    }

    [HttpPost, Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Edit(TaskFormViewModel vm)
    {
        var (item, me, myRank, fail) = await LoadManageableAsync(vm.Id);
        if (fail != null) return fail;

        vm.Assignees = await AssigneesAsync(me!, myRank, item!.AssignedToId);
        Validate(vm);
        if (!ModelState.IsValid) return View(vm);

        item.Title = vm.Title.Trim();
        item.Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim();
        item.DueDate = vm.DueDate.Date;
        item.Priority = vm.Priority;
        item.Status = vm.Status;
        item.AssignedToId = vm.AssignedToId;
        await _db.SaveChangesAsync();

        TempData["Message"] = "Task saved.";
        return RedirectToAction(nameof(Index), new { scope = "team" });
    }

    // ---------- Delete ----------
    [HttpPost, Authorize(Roles = AppRoles.TeamAccess)]
    public async Task<IActionResult> Delete(int id)
    {
        var (item, _, _, fail) = await LoadManageableAsync(id);
        if (fail != null) return fail;

        var stored = await _db.TaskAttachments
            .Where(a => a.TaskItemId == item!.Id)
            .Select(a => a.StoredName)
            .ToListAsync();

        _db.Tasks.Remove(item!);
        await _db.SaveChangesAsync();          // comments and file records are removed by the cascade
        foreach (var s in stored) _files.Delete(s);

        TempData["Message"] = "Task deleted.";
        return RedirectToAction(nameof(Index), new { scope = "team" });
    }

    // ---------- Status only (the one thing Employees can change) ----------
    [HttpPost]
    public async Task<IActionResult> ChangeStatus(int id, string status, string? returnUrl)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return Forbid();
        if (!TaskOptions.Statuses.Contains(status)) return BadRequest();

        var item = await _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.BusinessId == me.BusinessId);
        if (item == null) return NotFound();

        int myRank = await MyRankAsync(me);
        var ranks = await TaskRules.RankMapAsync(_userManager, me.BusinessId.Value);
        if (!TaskRules.CanChangeStatus(me.Id, myRank, item, ranks)) return Forbid();

        item.Status = status;
        await _db.SaveChangesAsync();

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(Index));
    }
}