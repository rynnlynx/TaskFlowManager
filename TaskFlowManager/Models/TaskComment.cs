using System.ComponentModel.DataAnnotations;

namespace TaskFlowManager.Models;

public class TaskComment
{
    public int Id { get; set; }

    public int TaskItemId { get; set; }
    public TaskItem? TaskItem { get; set; }

    public string AuthorId { get; set; } = string.Empty;
    public ApplicationUser? Author { get; set; }

    [Required, StringLength(1000)]
    public string Body { get; set; } = string.Empty;

    public bool IsSystem { get; set; }   // e.g. "Maria turned in this task"
    public DateTime CreatedAtUtc { get; set; }
}