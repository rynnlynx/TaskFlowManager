using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Models;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public class ProfileController : Controller
{
    private static readonly string[] EmploymentStatuses = { "Active", "On leave", "Inactive" };

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public ProfileController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    private async Task<string> TopRoleAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;
    }

    // Me, or someone in my own business. Anyone else comes back as null ("not found").
    private async Task<(ApplicationUser? Me, ApplicationUser? Person)> LoadAsync(string? id)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return (null, null);
        if (string.IsNullOrEmpty(id) || id == me.Id) return (me, me);

        var person = await _userManager.FindByIdAsync(id);
        if (person == null || me.BusinessId == null || person.BusinessId != me.BusinessId)
            return (me, null);
        return (me, person);
    }

    // ---------- View a profile (yours, or a teammate's) ----------
    public async Task<IActionResult> Index(string? id)
    {
        var (me, person) = await LoadAsync(id);
        if (me == null) return Challenge();
        if (person == null) return NotFound();

        bool isSelf = person.Id == me.Id;
        var myRole = await TopRoleAsync(me);
        var role = isSelf ? myRole : await TopRoleAsync(person);
        int myRank = AppRoles.Rank(myRole);
        bool clocks = AppRoles.CanClock(role);
        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;

        string? businessName = null;
        if (person.BusinessId != null)
        {
            businessName = await _db.Businesses.Where(b => b.Id == person.BusinessId)
                .Select(b => b.Name).FirstOrDefaultAsync();
        }

        ProfileRowViewModel Row(string label, string? text, bool isPrivate = false) => new()
        {
            Label = label,
            Hidden = isPrivate && !isSelf,
            OnlyYou = isPrivate && isSelf,
            Text = isPrivate && !isSelf ? null : text
        };

        var age = ProfileFormat.Age(person.Birthday, today);
        var vm = new ProfileViewModel
        {
            Id = person.Id,
            IsSelf = isSelf,
            CanEditWork = !isSelf && myRank >= AppRoles.Rank(AppRoles.CoOwner) && myRank > AppRoles.Rank(role),
            CanSeeTeam = myRank >= AppRoles.Rank(AppRoles.Supervisor),
            FullName = person.FullName,
            Email = person.Email ?? "",
            Role = role,
            RoleDisplay = AppRoles.Display(role),
            BusinessName = businessName,
            EmploymentStatus = person.EmploymentStatus
        };

        vm.ContactRows.Add(Row("Email", person.Email));
        vm.ContactRows.Add(Row("Phone number", person.PhoneNumber, person.HidePhone));
        vm.ContactRows.Add(Row("Address", person.Address, person.HideAddress));

        vm.PersonalRows.Add(Row("Birthday", person.Birthday?.ToString("MMMM d, yyyy"), person.HideBirthday));
        vm.PersonalRows.Add(Row("Age", age == null ? null : $"{age} years old", person.HideBirthday));

        vm.WorkRows.Add(Row("Position", AppRoles.Display(role)));
        vm.WorkRows.Add(Row("Employment status", person.EmploymentStatus));

        // Live status from the clock: the person themself, and Supervisor and above
        if (clocks && (isSelf || myRank >= AppRoles.Rank(AppRoles.Supervisor)))
        {
            var open = await _db.TimeEntries
                .Where(t => t.UserId == person.Id && t.EndTimeUtc == null)
                .OrderByDescending(t => t.StartTimeUtc)
                .FirstOrDefaultAsync();
            vm.WorkRows.Add(Row("Right now",
                open == null ? "Offline" : $"{open.Status} since {ManilaTime.ToManila(open.StartTimeUtc):h:mm tt}"));
        }

        if (person.DateJoinedUtc.Year >= 2000)
        {
            var joined = ManilaTime.ToManila(person.DateJoinedUtc).Date;
            vm.WorkRows.Add(Row("Date joined", joined.ToString("MMMM d, yyyy")));
            vm.WorkRows.Add(Row("Tenure", ProfileFormat.Tenure(joined, today)));
        }
        else
        {
            vm.WorkRows.Add(Row("Date joined", null));
        }

        // Salary: the person themself, and Owner and Co-Owner. Owners have no salary.
        if (clocks && (isSelf || myRank >= AppRoles.Rank(AppRoles.CoOwner)))
        {
            vm.WorkRows.Add(Row("Salary",
                person.Salary == null ? null : "₱" + person.Salary.Value.ToString("N2", CultureInfo.InvariantCulture)));
        }

        return View(vm);
    }

    // ---------- Edit my own profile ----------
    [HttpGet]
    public async Task<IActionResult> Edit()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();

        return View(new ProfileEditViewModel
        {
            FullName = me.FullName,
            Email = me.Email,
            Birthday = me.Birthday,
            PhoneNumber = me.PhoneNumber,
            Address = me.Address,
            HideBirthday = me.HideBirthday,
            HidePhone = me.HidePhone,
            HideAddress = me.HideAddress
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(ProfileEditViewModel vm)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();

        vm.Email = me.Email;
        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;
        if (vm.Birthday.HasValue && (vm.Birthday.Value.Date > today || vm.Birthday.Value.Year < 1900))
            ModelState.AddModelError(nameof(vm.Birthday), "Enter a valid birthday.");
        if (!ModelState.IsValid) return View(vm);

        me.FullName = vm.FullName.Trim();
        me.Birthday = vm.Birthday?.Date;
        me.PhoneNumber = string.IsNullOrWhiteSpace(vm.PhoneNumber) ? null : vm.PhoneNumber.Trim();
        me.Address = string.IsNullOrWhiteSpace(vm.Address) ? null : vm.Address.Trim();
        me.HideBirthday = vm.HideBirthday;
        me.HidePhone = vm.HidePhone;
        me.HideAddress = vm.HideAddress;

        var result = await _userManager.UpdateAsync(me);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(vm);
        }

        TempData["Message"] = "Profile saved.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Work details (salary, employment status, date joined) ----------
    // Owner and Co-Owner only, and only for people ranked below them
    private async Task<(ApplicationUser? Person, string Role, IActionResult? Fail)> LoadWorkEditableAsync(string id)
    {
        var (me, person) = await LoadAsync(id);
        if (me == null) return (null, "", Challenge());
        if (person == null || person.Id == me.Id) return (null, "", NotFound());

        int myRank = AppRoles.Rank(await TopRoleAsync(me));
        var role = await TopRoleAsync(person);
        if (myRank < AppRoles.Rank(AppRoles.CoOwner) || myRank <= AppRoles.Rank(role))
            return (null, "", Forbid());

        return (person, role, null);
    }

    [HttpGet]
    public async Task<IActionResult> EditWork(string id)
    {
        var (person, role, fail) = await LoadWorkEditableAsync(id);
        if (fail != null) return fail;

        return View(new WorkEditViewModel
        {
            Id = person!.Id,
            PersonName = person.FullName,
            ShowSalary = AppRoles.CanClock(role),
            EmploymentStatus = person.EmploymentStatus,
            Salary = person.Salary,
            DateJoined = person.DateJoinedUtc.Year >= 2000
                ? ManilaTime.ToManila(person.DateJoinedUtc).Date
                : ManilaTime.ToManila(DateTime.UtcNow).Date,
            Statuses = EmploymentStatuses.ToList()
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditWork(WorkEditViewModel vm)
    {
        var (person, role, fail) = await LoadWorkEditableAsync(vm.Id);
        if (fail != null) return fail;

        vm.PersonName = person!.FullName;
        vm.ShowSalary = AppRoles.CanClock(role);
        vm.Statuses = EmploymentStatuses.ToList();

        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;
        if (!EmploymentStatuses.Contains(vm.EmploymentStatus))
            ModelState.AddModelError(nameof(vm.EmploymentStatus), "Pick a valid status.");
        if (vm.DateJoined.Date > today || vm.DateJoined.Year < 2000)
            ModelState.AddModelError(nameof(vm.DateJoined), "Enter a valid date joined.");
        if (!ModelState.IsValid) return View(vm);

        person.EmploymentStatus = vm.EmploymentStatus;
        person.DateJoinedUtc = ManilaTime.ToUtc(vm.DateJoined.Date);
        if (vm.ShowSalary) person.Salary = vm.Salary;   // owners have no salary

        await _userManager.UpdateAsync(person);

        TempData["Message"] = $"{person.FullName}'s work details were saved.";
        return RedirectToAction(nameof(Index), new { id = person.Id });
    }
}