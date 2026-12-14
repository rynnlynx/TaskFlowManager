namespace TaskFlowManager.ViewModels;

public class ProfileViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

    public string Role { get; set; } = "Employee";
    public string RoleDisplay { get; set; } = "Employee";

    public string? BusinessName { get; set; }

    // Letter shown in the avatar circle (falls back to email if no name is set)
    public string Initial
    {
        get
        {
            var source = !string.IsNullOrWhiteSpace(FullName) ? FullName : Email;
            return string.IsNullOrWhiteSpace(source) ? "?" : source.Trim().Substring(0, 1).ToUpper();
        }
    }
}
