using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace TaskFlowManager.ViewModels;

public class ProfileRowViewModel
{
    public string Label { get; set; } = string.Empty;
    public string? Text { get; set; }
    public bool Hidden { get; set; }    // private, and the viewer isn't the owner
    public bool OnlyYou { get; set; }   // private, and the viewer is the owner
}

public class ProfileViewModel
{
    public string Id { get; set; } = string.Empty;
    public bool IsSelf { get; set; }
    public bool CanEditWork { get; set; }
    public bool CanSeeTeam { get; set; }

    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Employee";
    public string RoleDisplay { get; set; } = "Employee";
    public string? BusinessName { get; set; }
    public string EmploymentStatus { get; set; } = "Active";

    public List<ProfileRowViewModel> ContactRows { get; set; } = new();
    public List<ProfileRowViewModel> PersonalRows { get; set; } = new();
    public List<ProfileRowViewModel> WorkRows { get; set; } = new();

    public string Initial
    {
        get
        {
            var source = !string.IsNullOrWhiteSpace(FullName) ? FullName : Email;
            return string.IsNullOrWhiteSpace(source) ? "?" : source.Trim().Substring(0, 1).ToUpper();
        }
    }
}

public class ProfileEditViewModel
{
    [Required, StringLength(100), Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    public string? Email { get; set; }

    [DataType(DataType.Date)]
    public DateTime? Birthday { get; set; }

    [Phone, StringLength(30), Display(Name = "Phone number")]
    public string? PhoneNumber { get; set; }

    [StringLength(250)]
    public string? Address { get; set; }

    public bool HideBirthday { get; set; }
    public bool HidePhone { get; set; }
    public bool HideAddress { get; set; }
    public string? Id { get; set; }
    public bool HasPicture { get; set; }
}

public class WorkEditViewModel
{
    public string Id { get; set; } = string.Empty;
    public string? PersonName { get; set; }
    public bool ShowSalary { get; set; }

    [Required, Display(Name = "Employment status")]
    public string EmploymentStatus { get; set; } = "Active";

    [Range(0, 100000000)]
    public decimal? Salary { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Date joined")]
    public DateTime DateJoined { get; set; }

    [ValidateNever]
    public List<string> Statuses { get; set; } = new();
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Enter your current password."), DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a new password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "The new password must be at least 8 characters.")]
    [DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm your new password.")]
    [DataType(DataType.Password), Display(Name = "Confirm new password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The new password and confirmation do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class DeleteAccountViewModel
{
    [Required(ErrorMessage = "Enter your password to confirm."), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Type DELETE to confirm.")]
    [Display(Name = "Confirmation")]
    public string ConfirmText { get; set; } = string.Empty;
}

public class AccountSettingsViewModel
{
    public string Email { get; set; } = string.Empty;
    public bool IsOwner { get; set; }
    public int OtherMemberCount { get; set; }
    public bool OwnerMustWait => IsOwner && OtherMemberCount > 0;

    public ChangePasswordViewModel ChangePassword { get; set; } = new();
    public DeleteAccountViewModel Delete { get; set; } = new();

    public List<string> ChangePasswordErrors { get; set; } = new();
    public List<string> DeleteErrors { get; set; } = new();
}
