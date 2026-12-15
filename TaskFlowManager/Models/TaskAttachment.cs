using System.ComponentModel.DataAnnotations;

namespace TaskFlowManager.Models;

public class TaskAttachment
{
    public int Id { get; set; }

    public int TaskItemId { get; set; }
    public TaskItem? TaskItem { get; set; }

    public string UploadedById { get; set; } = string.Empty;
    public ApplicationUser? UploadedBy { get; set; }

    [Required, StringLength(255)]
    public string FileName { get; set; } = string.Empty;   // what people see

    [Required, StringLength(50)]
    public string StoredName { get; set; } = string.Empty; // random name on disk

    public long SizeBytes { get; set; }
    public DateTime UploadedAtUtc { get; set; }
}