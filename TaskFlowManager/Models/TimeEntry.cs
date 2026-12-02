namespace TaskFlowManager.Models;

public class TimeEntry
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    public int BusinessId { get; set; }
    public Business? Business { get; set; }

    public string Status { get; set; } = "Working";   // Working, Break, Lunch, ...
    public DateTime StartTimeUtc { get; set; }
    public DateTime? EndTimeUtc { get; set; }          // null = still open

    // Filled in when a supervisor, manager, or owner edits the entry (used later)
    public string? EditedById { get; set; }
    public ApplicationUser? EditedBy { get; set; }
    public DateTime? EditedAtUtc { get; set; }
}

