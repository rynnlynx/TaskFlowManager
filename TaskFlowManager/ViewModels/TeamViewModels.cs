namespace TaskFlowManager.ViewModels;

public class TeamMemberViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Employee";
}

public class TeamIndexViewModel
{
    public string BusinessName { get; set; } = string.Empty;
    public string InviteCode { get; set; } = string.Empty;
    public List<TeamMemberViewModel> Members { get; set; } = new();
}