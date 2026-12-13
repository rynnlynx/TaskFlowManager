using System.ComponentModel.DataAnnotations;

namespace TaskFlowManager.Models;

public class Announcement
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Body { get; set; } = string.Empty;

    // Highest role rank that can see it (see AppRoles.Rank). 2 = Supervisors and Employees.
    public int AudienceRank { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? EditedAtUtc { get; set; }

    public int BusinessId { get; set; }
    public Business? Business { get; set; }

    public string AuthorId { get; set; } = string.Empty;
    public ApplicationUser? Author { get; set; }
}