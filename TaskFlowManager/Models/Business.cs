namespace TaskFlowManager.Models;

public class Business
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string InviteCode { get; set; } = string.Empty; // employees use this to join
    public List<ApplicationUser> Members { get; set; } = new();
    public List<TaskItem> Tasks { get; set; } = new();
    public List<CalendarEvent> Events { get; set; } = new();
}