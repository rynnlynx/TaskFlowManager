namespace TaskFlowManager.ViewModels;

public class TaskDetailsViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DueText { get; set; } = string.Empty;
    public bool IsOverdue { get; set; }
    public bool IsToday { get; set; }
    public string Priority { get; set; } = "Medium";
    public string Status { get; set; } = "To Do";
    public string AssignedTo { get; set; } = "Unassigned";
    public string CreatedBy { get; set; } = "-";

    public bool CanManage { get; set; }
    public bool CanChangeStatus { get; set; }
    public bool IsInvolved { get; set; }
    public bool CanTurnIn { get; set; }

    public string? AssignedToId { get; set; }
    public string? CreatedById { get; set; }

    public List<TaskCommentRow> Comments { get; set; } = new();
    public List<TaskFileRow> Files { get; set; } = new();
}

public class TaskCommentRow
{
    public int Id { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string PostedText { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
    public bool CanDelete { get; set; }
    public string AuthorId { get; set; } = string.Empty;
}

public class TaskFileRow
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string SizeText { get; set; } = string.Empty;
    public string UploadedBy { get; set; } = string.Empty;
    public string UploadedText { get; set; } = string.Empty;
    public bool CanDelete { get; set; }
}