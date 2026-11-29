using Microsoft.AspNetCore.Identity;
using TaskFlowManager.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public int? BusinessId { get; set; }
    public Business? Business { get; set; }
}