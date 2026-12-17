using Microsoft.AspNetCore.Identity;
using TaskFlowManager.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public int? BusinessId { get; set; }
    public Business? Business { get; set; }

    public DateTime? Birthday { get; set; }
    public string? Address { get; set; }
    public DateTime DateJoinedUtc { get; set; }
    public decimal? Salary { get; set; }
    public string EmploymentStatus { get; set; } = "Active";

    public bool HideBirthday { get; set; }
    public bool HidePhone { get; set; }
    public bool HideAddress { get; set; }
    public string? ProfilePicture { get; set; }   // random file name, or null
}