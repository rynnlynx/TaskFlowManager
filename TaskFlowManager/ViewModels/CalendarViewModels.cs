using System.ComponentModel.DataAnnotations;

namespace TaskFlowManager.ViewModels;

public class CalendarCardViewModel
{
    // "compact" = small month view on the Home page, "full" = big calendar on the Calendar page
    public string Mode { get; set; } = "compact";
    public bool IsCompact => Mode != "full";
    public DateTime Today { get; set; }
    public DateTime InitialDate { get; set; }
    public bool CanManageEvents { get; set; }
    public List<CalendarEventItemViewModel> Events { get; set; } = new();
    public List<CalendarTaskItemViewModel> Tasks { get; set; } = new();
}

public class CalendarEventItemViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string? Notes { get; set; }
}

public class CalendarTaskItemViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public string Priority { get; set; } = "Medium";
    public string Status { get; set; } = "To Do";
    public string AssignedTo { get; set; } = "Unassigned";
}

public class CalendarEventFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required, Display(Name = "Starts")]
    public DateTime StartTime { get; set; }

    [Required, Display(Name = "Ends")]
    public DateTime EndTime { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public DateTime ReturnDate { get; set; } = DateTime.Today;

    // Where to go after saving: "Home" or "Calendar"
    public string ReturnTo { get; set; } = "Home";
}

public class CalendarPageViewModel
{
    public bool HasBusiness { get; set; } = true;
    public bool CanManageEvents { get; set; }
    public DateTime Today { get; set; }
    public List<CalendarEventItemViewModel> Upcoming { get; set; } = new();
}
