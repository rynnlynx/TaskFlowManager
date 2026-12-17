namespace TaskFlowManager.ViewModels;

public class ClockCardViewModel
{
    public bool CanClock { get; set; }          // false = owner view ("Who's working")
    public bool ClockedIn { get; set; }
    public string Status { get; set; } = "Working";
    public string SinceText { get; set; } = string.Empty;
    public int WorkedSeconds { get; set; }
    public bool IsCounting { get; set; }        // true when the current status counts as work
    public List<string> Statuses { get; set; } = new();

    public List<ClockTeamRow> Team { get; set; } = new();
    public int OnlineCount { get; set; }
}

public class ClockTeamRow
{
    public string Name { get; set; } = string.Empty;
    public string RoleDisplay { get; set; } = string.Empty;
    public string Status { get; set; } = "Offline";
    public string Since { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
}
