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
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly TaskFileStore _files;

    private readonly ProfilePictureStore _pictures;

    public ProfileController(UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext db,
        TaskFileStore files,
        ProfilePictureStore pictures)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _files = files;
        _pictures = pictures;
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
            HideAddress = me.HideAddress,
            Id = me.Id,
            HasPicture = me.ProfilePicture != null,
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(ProfileEditViewModel vm)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();

        vm.Email = me.Email;
        vm.Id = me.Id;
        vm.HasPicture = me.ProfilePicture != null;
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

    // ---------- Profile picture ----------
    // Served only to logged-in people in the same business
    [HttpGet]
    public async Task<IActionResult> Photo(string id)
    {
        var (me, person) = await LoadAsync(id);
        if (me == null) return Challenge();
        if (person?.ProfilePicture == null) return NotFound();

        var stream = _pictures.Open(person.ProfilePicture);
        if (stream == null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, max-age=86400";   // the ?v= in the link changes when the photo does
        return File(stream, ProfilePictureStore.ContentTypeFor(person.ProfilePicture));
    }

    [HttpPost]
    [RequestSizeLimit(4_000_000)]
    public async Task<IActionResult> UploadPicture(IFormFile? picture)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();

        if (picture == null || picture.Length == 0)
        {
            TempData["PhotoError"] = "Choose a photo first.";
            return RedirectToAction(nameof(Edit));
        }
        if (picture.Length > ProfilePictureStore.MaxBytes)
        {
            TempData["PhotoError"] = "That photo is larger than 2 MB.";
            return RedirectToAction(nameof(Edit));
        }

        var stored = await _pictures.SaveAsync(picture);
        if (stored == null)
        {
            TempData["PhotoError"] = "Use a PNG or JPG image.";
            return RedirectToAction(nameof(Edit));
        }

        var old = me.ProfilePicture;
        me.ProfilePicture = stored;
        await _userManager.UpdateAsync(me);
        if (old != null) _pictures.Delete(old);

        TempData["Message"] = "Profile picture updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> RemovePicture()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();

        var old = me.ProfilePicture;
        if (old != null)
        {
            me.ProfilePicture = null;
            await _userManager.UpdateAsync(me);
            _pictures.Delete(old);
        }

        TempData["Message"] = "Profile picture removed.";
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

    // ---------- Account settings: change password + delete account ----------
    private async Task<AccountSettingsViewModel> BuildSettingsAsync(ApplicationUser me)
    {
        bool isOwner = await TopRoleAsync(me) == AppRoles.Owner;
        int others = me.BusinessId == null
            ? 0
            : await _userManager.Users.CountAsync(u => u.BusinessId == me.BusinessId && u.Id != me.Id);

        return new AccountSettingsViewModel
        {
            Email = me.Email ?? "",
            IsOwner = isOwner,
            OtherMemberCount = others
        };
    }

    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();
        return View(await BuildSettingsAsync(me));
    }

    [HttpPost]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "ChangePassword")] ChangePasswordViewModel vm)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();

        var model = await BuildSettingsAsync(me);
        if (!ModelState.IsValid) return View("Settings", model);

        var result = await _userManager.ChangePasswordAsync(me, vm.CurrentPassword, vm.NewPassword);
        if (!result.Succeeded)
        {
            model.ChangePasswordErrors = result.Errors.Select(e => e.Description).ToList();
            return View("Settings", model);
        }

        // Changing the password resets the security stamp, so sign in again to keep this session alive
        await _signInManager.RefreshSignInAsync(me);

        TempData["Message"] = "Your password was changed.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteAccount([Bind(Prefix = "Delete")] DeleteAccountViewModel vm)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me == null) return Challenge();

        var model = await BuildSettingsAsync(me);

        // The Owner can't be replaced in this app, so the Owner may only leave when nobody else is in the business
        if (model.OwnerMustWait)
        {
            model.DeleteErrors.Add("As the Owner, you can only delete your account when you are the only person left in the business.");
            return View("Settings", model);
        }

        if (!string.Equals(vm.ConfirmText?.Trim(), "DELETE", StringComparison.OrdinalIgnoreCase))
            ModelState.AddModelError("Delete.ConfirmText", "Type DELETE to confirm.");
        if (!ModelState.IsValid) return View("Settings", model);

        if (!await _userManager.CheckPasswordAsync(me, vm.Password))
        {
            model.DeleteErrors.Add("That password isn't correct.");
            return View("Settings", model);
        }

        var id = me.Id;
        var pictureFile = me.ProfilePicture;
        int? businessId = me.BusinessId;
        bool deleteBusiness = model.IsOwner && businessId != null;   // sole member, so the business goes too
        var storedFiles = new List<string>();

        await using var tx = await _db.Database.BeginTransactionAsync();

        // Names of uploaded files, so they can be removed from disk after the database is cleaned
        storedFiles.AddRange(await _db.TaskAttachments
            .Where(a => a.UploadedById == id).Select(a => a.StoredName).ToListAsync());
        if (deleteBusiness)
        {
            storedFiles.AddRange(await _db.TaskAttachments
                .Where(a => a.TaskItem!.BusinessId == businessId).Select(a => a.StoredName).ToListAsync());
        }

        // Their own activity goes away
        await _db.TaskComments.Where(c => c.AuthorId == id).ExecuteDeleteAsync();
        await _db.TaskAttachments.Where(a => a.UploadedById == id).ExecuteDeleteAsync();
        await _db.TimeEntries.Where(t => t.UserId == id).ExecuteDeleteAsync();
        await _db.Announcements.Where(a => a.AuthorId == id).ExecuteDeleteAsync();

        // Tasks stay for the team, but no longer point at this person
        await _db.Tasks.Where(t => t.AssignedToId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.AssignedToId, (string?)null));
        await _db.Tasks.Where(t => t.CreatedById == id)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.CreatedById, (string?)null));
        await _db.TimeEntries.Where(t => t.EditedById == id)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.EditedById, (string?)null));

        if (deleteBusiness)
        {
            await _db.Tasks.Where(t => t.BusinessId == businessId).ExecuteDeleteAsync();   // comments and files cascade
            await _db.CalendarEvents.Where(e => e.BusinessId == businessId).ExecuteDeleteAsync();
        }

        var result = await _userManager.DeleteAsync(me);
        if (!result.Succeeded)
        {
            await tx.RollbackAsync();
            model.DeleteErrors = result.Errors.Select(e => e.Description).ToList();
            return View("Settings", model);
        }

        if (deleteBusiness)
            await _db.Businesses.Where(b => b.Id == businessId).ExecuteDeleteAsync();

        await tx.CommitAsync();

        foreach (var stored in storedFiles)
        {
            try { _files.Delete(stored); } catch { /* a leftover file isn't worth failing over */ }
        }

        if (pictureFile != null)
        {
            try { _pictures.Delete(pictureFile); } catch { /* a leftover file isn't worth failing over */ }
        }

        await _signInManager.SignOutAsync();
        return LocalRedirect("/Identity/Account/Login");
    }
}
