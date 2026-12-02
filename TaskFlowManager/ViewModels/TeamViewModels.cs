namespace TaskFlowManager.ViewModels;

public class TeamMemberViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Employee";
    public string RoleDisplay { get; set; } = "Employee";

    // Roles the logged-in user is allowed to move this person to
    public List<string> PromoteOptions { get; set; } = new();
    public List<string> DemoteOptions { get; set; } = new();
}

public class TeamIndexViewModel
{
    public string BusinessName { get; set; } = string.Empty;
    public string InviteCode { get; set; } = string.Empty;
    public bool CanManageRoles { get; set; }
    public List<TeamMemberViewModel> Members { get; set; } = new();
}