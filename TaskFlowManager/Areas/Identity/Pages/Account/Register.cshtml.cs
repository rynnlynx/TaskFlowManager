using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;

namespace TaskFlowManager.Areas.Identity.Pages.Account;

public class RegisterModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public RegisterModel(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext db)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public string Role { get; set; } = "employee";

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required, Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(100, MinimumLength = 8)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password), Display(Name = "Confirm password")]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Display(Name = "Business name")]
        public string? BusinessName { get; set; }

        [Display(Name = "Invite code")]
        public string? InviteCode { get; set; }
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        Role = Role == "owner" ? "owner" : "employee";
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ReturnUrl = returnUrl;
        Role = Role == "owner" ? "owner" : "employee";
        bool isOwner = Role == "owner";

        if (isOwner && string.IsNullOrWhiteSpace(Input.BusinessName))
            ModelState.AddModelError("Input.BusinessName", "Please enter your business name.");
        if (!isOwner && string.IsNullOrWhiteSpace(Input.InviteCode))
            ModelState.AddModelError("Input.InviteCode", "Please enter your invite code.");

        if (!ModelState.IsValid) return Page();

        var user = new ApplicationUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            FullName = Input.FullName,
            DateJoinedUtc = DateTime.UtcNow
        };

        if (isOwner)
        {
            // EF saves the new Business together with the user via the navigation property
            user.Business = new Business
            {
                Name = Input.BusinessName!.Trim(),
                InviteCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)) // e.g. 9F3A1C07
            };
        }
        else
        {
            var code = Input.InviteCode!.Trim().ToUpper();
            var business = await _db.Businesses.FirstOrDefaultAsync(b => b.InviteCode == code);
            if (business == null)
            {
                ModelState.AddModelError("Input.InviteCode", "That invite code isn't valid.");
                return Page();
            }
            user.BusinessId = business.Id;
        }

        var result = await _userManager.CreateAsync(user, Input.Password);

        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, isOwner ? "Owner" : "Employee");
            await _signInManager.SignInAsync(user, isPersistent: false);
            return LocalRedirect(returnUrl);
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError(string.Empty, error.Description);

        return Page();
    }
}