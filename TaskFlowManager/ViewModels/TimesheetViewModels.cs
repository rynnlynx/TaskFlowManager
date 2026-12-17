using System.ComponentModel.DataAnnotations;

namespace TaskFlowManager.ViewModels;

public class TimesheetIndexViewModel
{
    public string DateValue { get; set; } = string.Empty;   // yyyy-MM-dd
    public string TodayValue { get; set; } = string.Empty;
    public string DateLabel { get; set; } = string.Empty;
    public string PrevDate { get; set; } = string.Empty;
    public string NextDate { get; set; } = string.Empty;
    public bool IsToday { get; set; }

    public int OnlineCount { get; set; }
    public List<LiveStatusRow> Live { get; set; } = new();
    public List<TimesheetEntryRow> Entries { get; set; } = new();
}

public class LiveStatusRow
{
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string RoleDisplay { get; set; } = string.Empty;
    public string Status { get; set; } = "Offline";
    public string Since { get; set; } = string.Empty;
    public string WorkedText { get; set; } = "0h 0m";
    public string UserId { get; set; } = string.Empty;
}

public class TimesheetEntryRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string RoleDisplay { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StartText { get; set; } = string.Empty;
    public string EndText { get; set; } = string.Empty;
    public string DurationText { get; set; } = string.Empty;
    public string? EditedText { get; set; }
    public bool CanEdit { get; set; }
    public string UserId { get; set; } = string.Empty;
}

public class EditTimeEntryViewModel
{
    public int Id { get; set; }
    public string? Date { get; set; }
    public string? PersonName { get; set; }

    [Required]
    public string Status { get; set; } = "Working";

    [Required, Display(Name = "Start time")]
    public DateTime StartLocal { get; set; }

    [Display(Name = "End time")]
    public DateTime? EndLocal { get; set; }

    public List<string> Statuses { get; set; } = new();
}