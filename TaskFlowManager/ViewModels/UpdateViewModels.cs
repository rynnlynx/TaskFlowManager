using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace TaskFlowManager.ViewModels;

public class UpdatesIndexViewModel
{
    public bool CanPost { get; set; }
    public List<UpdateRowViewModel> Items { get; set; } = new();
}

public class UpdateRowViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Preview { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    public string AuthorRoleDisplay { get; set; } = string.Empty;
    public string AudienceText { get; set; } = string.Empty;
    public string PostedText { get; set; } = string.Empty;
    public string? EditedText { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public string AuthorId { get; set; } = string.Empty;
}

public class AudienceOption
{
    public int Rank { get; set; }
    public string Label { get; set; } = string.Empty;
}

public class UpdateFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(2000), Display(Name = "Message")]
    public string Body { get; set; } = string.Empty;

    [Display(Name = "Who can see this")]
    public int AudienceRank { get; set; }

    [ValidateNever]
    public List<AudienceOption> Options { get; set; } = new();
}