using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Models;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Services;

public static class TaskRules
{
    // userId -> highest role rank, for everyone in the business
    public static async Task<Dictionary<string, int>> RankMapAsync(
        UserManager<ApplicationUser> users, int businessId)
    {
        var list = await users.Users.Where(u => u.BusinessId == businessId).ToListAsync();
        var map = new Dictionary<string, int>();
        foreach (var u in list)
        {
            var roles = await users.GetRolesAsync(u);
            map[u.Id] = roles.Select(AppRoles.Rank).DefaultIfEmpty(1).Max();
        }
        return map;
    }

    public static bool CanManage(string myId, int myRank, TaskItem t, Dictionary<string, int> ranks)
    {
        if (myRank < AppRoles.Rank(AppRoles.Supervisor)) return false;          // Employees never edit
        if (t.AssignedToId == null || t.AssignedToId == myId || t.CreatedById == myId) return true;
        return ranks.TryGetValue(t.AssignedToId, out var r) && r < myRank;      // assignee ranked below me
    }

    public static bool CanChangeStatus(string myId, int myRank, TaskItem t, Dictionary<string, int> ranks) =>
        t.AssignedToId == myId || CanManage(myId, myRank, t, ranks);

    public static TaskRowViewModel ToRow(
        TaskItem t, string myId, int myRank, Dictionary<string, int> ranks, DateTime today)
    {
        bool manage = CanManage(myId, myRank, t, ranks);
        return new TaskRowViewModel
        {
            Id = t.Id,
            Title = t.Title,
            Description = t.Description,
            DueText = t.DueDate.ToString("MMM d"),
            IsOverdue = t.Status != TaskOptions.Done && t.DueDate.Date < today,
            IsToday = t.DueDate.Date == today,
            Priority = t.Priority,
            Status = t.Status,
            AssignedTo = t.AssignedTo?.FullName ?? "Unassigned",
            CanManage = manage,
            CanChangeStatus = manage || t.AssignedToId == myId,
            AssignedToId = t.AssignedToId,
        };
    }

    // Who can open the task page: the assignee, the creator, and any lead in the business
    public static bool CanView(string myId, int myRank, TaskItem t) =>
        t.AssignedToId == myId || t.CreatedById == myId
        || myRank >= AppRoles.Rank(AppRoles.Supervisor);

    // Who can comment and upload: the assignee, the creator, and anyone who can edit the task
    public static bool IsInvolved(string myId, int myRank, TaskItem t, Dictionary<string, int> ranks) =>
        t.AssignedToId == myId || t.CreatedById == myId || CanManage(myId, myRank, t, ranks);
}
