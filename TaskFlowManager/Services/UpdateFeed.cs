using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Services;

public static class UpdateFeed
{
    public static async Task<List<UpdateRowViewModel>> LoadAsync(
        ApplicationDbContext db, UserManager<ApplicationUser> users,
        ApplicationUser me, string myRole, int? take = null)
    {
        int bid = me.BusinessId!.Value;
        int myRank = AppRoles.Rank(myRole);
        bool isOwnerLevel = myRank >= AppRoles.Rank(AppRoles.CoOwner);

        var query = db.Announcements.Include(a => a.Author).Where(a => a.BusinessId == bid);

        // Owner and Co-Owner see everything. Everyone else sees updates aimed at their rank,
        // plus anything they wrote themselves.
        if (!isOwnerLevel)
            query = query.Where(a => a.AudienceRank >= myRank || a.AuthorId == me.Id);

        var ordered = query.OrderByDescending(a => a.CreatedAtUtc);
        var items = take.HasValue ? await ordered.Take(take.Value).ToListAsync()
                                  : await ordered.ToListAsync();

        var roleByAuthor = new Dictionary<string, string>();
        var rows = new List<UpdateRowViewModel>();

        foreach (var a in items)
        {
            if (!roleByAuthor.TryGetValue(a.AuthorId, out var authorRole))
            {
                var roles = await users.GetRolesAsync(a.Author!);
                authorRole = roles.OrderByDescending(AppRoles.Rank).FirstOrDefault() ?? AppRoles.Employee;
                roleByAuthor[a.AuthorId] = authorRole;
            }

            bool mine = a.AuthorId == me.Id;
            bool canPost = AppRoles.CanPost(myRole);

            rows.Add(new UpdateRowViewModel
            {
                Id = a.Id,
                Title = a.Title,
                Body = a.Body,
                Preview = a.Body.Length > 140 ? a.Body[..140].TrimEnd() + "..." : a.Body,
                AuthorName = a.Author!.FullName,
                AuthorId = a.AuthorId,
                AuthorRole = authorRole,
                AuthorRoleDisplay = AppRoles.Display(authorRole),
                AudienceText = AppRoles.AudienceLabel(a.AudienceRank),
                PostedText = ManilaTime.ToManila(a.CreatedAtUtc).ToString("MMM d, h:mm tt"),
                EditedText = a.EditedAtUtc.HasValue
                    ? "Edited " + ManilaTime.ToManila(a.EditedAtUtc.Value).ToString("MMM d, h:mm tt")
                    : null,
                CanEdit = mine && canPost,
                CanDelete = (mine && canPost) || (isOwnerLevel && myRank > AppRoles.Rank(authorRole))
            });
        }

        return rows;
    }
}