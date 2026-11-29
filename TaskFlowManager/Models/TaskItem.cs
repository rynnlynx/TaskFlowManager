namespace TaskFlowManager.Models;

public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = "To Do";     // To Do, In Progress, Done
    public string Priority { get; set; } = "Medium";  // Low, Medium, High

    public int BusinessId { get; set; }
    public Business? Business { get; set; }

    public string? AssignedToId { get; set; }
    public ApplicationUser? AssignedTo { get; set; }

    public string? CreatedById { get; set; }
    public ApplicationUser? CreatedBy { get; set; }
}
