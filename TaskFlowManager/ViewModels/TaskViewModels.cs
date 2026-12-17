using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace TaskFlowManager.ViewModels;

public class TasksIndexViewModel
{
    public string Scope { get; set; } = "mine";     // mine | team
    public string? Status { get; set; }              // null = all
    public string Sort { get; set; } = "due";        // due | priority | status
    public bool IsLead { get; set; }
    public int Total { get; set; }
    public Dictionary<string, int> Counts { get; set; } = new();
    public List<TaskRowViewModel> Rows { get; set; } = new();
}

public class TaskRowViewModel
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
    public bool CanManage { get; set; }
    public bool CanChangeStatus { get; set; }
    public string? AssignedToId { get; set; }
}

public class AssigneeOption
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
}

public class TaskFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Required, Display(Name = "Due date")]
    public DateTime DueDate { get; set; }

    [Required]
    public string Priority { get; set; } = "Medium";

    [Required]
    public string Status { get; set; } = "To Do";

    [Display(Name = "Assign to")]
    public string? AssignedToId { get; set; }

    [ValidateNever]
    public List<AssigneeOption> Assignees { get; set; } = new();
}

public class TodoCardViewModel
{
    public List<TaskRowViewModel> Items { get; set; } = new();
    public int OpenCount { get; set; }
    public int LaterCount => Math.Max(0, OpenCount - Items.Count);
}