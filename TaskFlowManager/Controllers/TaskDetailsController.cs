using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowManager.Data;
using TaskFlowManager.Models;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
public class TaskDetailsController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;
    private readonly TaskFileStore _files;

    public TaskDetailsController(UserManager<ApplicationUser> userManager,
        ApplicationDbContext db, TaskFileStore files)
    {
        _userManager = userManager;
        _db = db;
        _files = files;
    }

    private sealed class TaskContext
    {
        public TaskItem Task = null!;
        public ApplicationUser Me = null!;
        public bool Manage, ChangeStatus, Involved;
    }

    // Loads the task only if it is in my business AND I'm allowed to see it
    private async Task<(TaskContext? Ctx, IActionResult? Fail)> LoadAsync(int id)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.BusinessId == null) return (null, Forbid());

        var task = await _db.Tasks
            .Include(t => t.AssignedTo)
            .Include(t => t.CreatedBy)
            .FirstOrDefaultAsync(t => t.Id == id && t.BusinessId == me.BusinessId);
        if (task == null) return (null, NotFound());

        var roles = await _userManager.GetRolesAsync(me);
        int rank = roles.Select(AppRoles.Rank).DefaultIfEmpty(1).Max();

        if (!TaskRules.CanView(me.Id, rank, task)) return (null, NotFound());

        var ranks = await TaskRules.RankMapAsync(_userManager, me.BusinessId.Value);
        return (new TaskContext
        {
            Task = task,
            Me = me,
            Manage = TaskRules.CanManage(me.Id, rank, task, ranks),
            ChangeStatus = TaskRules.CanChangeStatus(me.Id, rank, task, ranks),
            Involved = TaskRules.IsInvolved(me.Id, rank, task, ranks)
        }, null);
    }

    private IActionResult Back(int id, string fragment) =>
        Redirect(Url.Action(nameof(Index), new { id }) + "#" + fragment);

    private static string SizeText(long b) =>
        b < 1024 * 1024 ? $"{Math.Max(1, b / 1024)} KB" : $"{b / 1048576.0:0.0} MB";

    private static string CleanName(string raw)
    {
        var name = Path.GetFileName(raw);
        var ext = Path.GetExtension(name);
        var stem = Path.GetFileNameWithoutExtension(name);
        if (stem.Length > 120) stem = stem[..120];
        return stem + ext;
    }

    // ---------- Read ----------
    public async Task<IActionResult> Index(int id)
    {
        var (c, fail) = await LoadAsync(id);
        if (fail != null) return fail;
        var t = c!.Task;
        var today = ManilaTime.ToManila(DateTime.UtcNow).Date;

        var comments = await _db.TaskComments.Include(x => x.Author)
            .Where(x => x.TaskItemId == id).OrderBy(x => x.CreatedAtUtc).ToListAsync();
        var files = await _db.TaskAttachments.Include(x => x.UploadedBy)
            .Where(x => x.TaskItemId == id).OrderBy(x => x.UploadedAtUtc).ToListAsync();

        return View(new TaskDetailsViewModel
        {
            Id = t.Id,
            Title = t.Title,
            Description = t.Description,
            DueText = t.DueDate.ToString("ddd, MMM d, yyyy"),
            IsOverdue = t.Status != TaskOptions.Done && t.DueDate.Date < today,
            IsToday = t.DueDate.Date == today,
            Priority = t.Priority,
            Status = t.Status,
            AssignedTo = t.AssignedTo?.FullName ?? "Unassigned",
            CreatedBy = t.CreatedBy?.FullName ?? "-",
            CanManage = c.Manage,
            CanChangeStatus = c.ChangeStatus,
            IsInvolved = c.Involved,
            AssignedToId = t.AssignedToId,
            CreatedById = t.CreatedById,
            CanTurnIn = c.ChangeStatus && t.Status != TaskOptions.Done,
            Comments = comments.Select(x => new TaskCommentRow
            {
                Id = x.Id,
                AuthorName = x.Author?.FullName ?? "",
                AuthorId = x.AuthorId,
                Body = x.Body,
                PostedText = ManilaTime.ToManila(x.CreatedAtUtc).ToString("MMM d, h:mm tt"),
                IsSystem = x.IsSystem,
                CanDelete = !x.IsSystem && (x.AuthorId == c.Me.Id || c.Manage)
            }).ToList(),
            Files = files.Select(x => new TaskFileRow
            {
                Id = x.Id,
                FileName = x.FileName,
                SizeText = SizeText(x.SizeBytes),
                UploadedBy = x.UploadedBy?.FullName ?? "",
                UploadedText = ManilaTime.ToManila(x.UploadedAtUtc).ToString("MMM d, h:mm tt"),
                CanDelete = x.UploadedById == c.Me.Id || c.Manage
            }).ToList()
        });
    }

    // ---------- Comments ----------
    [HttpPost]
    public async Task<IActionResult> AddComment(int id, string? body)
    {
        var (c, fail) = await LoadAsync(id);
        if (fail != null) return fail;
        if (!c!.Involved) return Forbid();

        body = body?.Trim();
        if (string.IsNullOrEmpty(body) || body.Length > 1000)
        {
            TempData["TaskError"] = "Write a comment up to 1,000 characters.";
            return Back(id, "comments");
        }

        _db.TaskComments.Add(new TaskComment
        {
            TaskItemId = id,
            AuthorId = c.Me.Id,
            Body = body,
            CreatedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Back(id, "comments");
    }

    [HttpPost]
    public async Task<IActionResult> DeleteComment(int id, int commentId)
    {
        var (c, fail) = await LoadAsync(id);
        if (fail != null) return fail;

        var comment = await _db.TaskComments
            .FirstOrDefaultAsync(x => x.Id == commentId && x.TaskItemId == id);
        if (comment == null) return NotFound();
        if (comment.IsSystem || (comment.AuthorId != c!.Me.Id && !c.Manage)) return Forbid();

        _db.TaskComments.Remove(comment);
        await _db.SaveChangesAsync();
        return Back(id, "comments");
    }

    // ---------- Files ----------
    [HttpPost]
    [RequestSizeLimit(55_000_000)]
    public async Task<IActionResult> Upload(int id, List<IFormFile> files)
    {
        var (c, fail) = await LoadAsync(id);
        if (fail != null) return fail;
        if (!c!.Involved) return Forbid();

        var picked = files.Where(f => f.Length > 0).ToList();
        if (picked.Count == 0)
        {
            TempData["TaskError"] = "Choose a file to upload.";
            return Back(id, "files");
        }
        if (picked.Count > TaskFileStore.MaxFilesPerUpload)
        {
            TempData["TaskError"] = $"Upload up to {TaskFileStore.MaxFilesPerUpload} files at a time.";
            return Back(id, "files");
        }

        // Check everything first so a bad file doesn't leave a half-finished upload
        foreach (var f in picked)
        {
            var ext = Path.GetExtension(f.FileName);
            if (!TaskFileStore.AllowedExtensions.Contains(ext))
            {
                TempData["TaskError"] = $"\"{CleanName(f.FileName)}\" isn't an allowed file type. " +
                                        "Use PDF, Word, Excel, PowerPoint, CSV, TXT, PNG, or JPG.";
                return Back(id, "files");
            }
            if (f.Length > TaskFileStore.MaxBytes)
            {
                TempData["TaskError"] = $"\"{CleanName(f.FileName)}\" is larger than 10 MB.";
                return Back(id, "files");
            }
        }

        foreach (var f in picked)
        {
            var stored = await _files.SaveAsync(f);
            _db.TaskAttachments.Add(new TaskAttachment
            {
                TaskItemId = id,
                UploadedById = c.Me.Id,
                FileName = CleanName(f.FileName),
                StoredName = stored,
                SizeBytes = f.Length,
                UploadedAtUtc = DateTime.UtcNow
            });
        }
        await _db.SaveChangesAsync();

        TempData["Message"] = picked.Count == 1 ? "File uploaded." : $"{picked.Count} files uploaded.";
        return Back(id, "files");
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, int fileId)
    {
        var (c, fail) = await LoadAsync(id);
        if (fail != null) return fail;

        var att = await _db.TaskAttachments.FirstOrDefaultAsync(a => a.Id == fileId && a.TaskItemId == id);
        if (att == null) return NotFound();

        var stream = _files.Open(att.StoredName);
        if (stream == null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, "application/octet-stream", att.FileName);   // always a download, never displayed
    }

    [HttpPost]
    public async Task<IActionResult> DeleteFile(int id, int fileId)
    {
        var (c, fail) = await LoadAsync(id);
        if (fail != null) return fail;

        var att = await _db.TaskAttachments.FirstOrDefaultAsync(a => a.Id == fileId && a.TaskItemId == id);
        if (att == null) return NotFound();
        if (att.UploadedById != c!.Me.Id && !c.Manage) return Forbid();

        _db.TaskAttachments.Remove(att);
        await _db.SaveChangesAsync();
        _files.Delete(att.StoredName);

        TempData["Message"] = "File deleted.";
        return Back(id, "files");
    }

    // ---------- Turn in ----------
    [HttpPost]
    public async Task<IActionResult> TurnIn(int id, string? note)
    {
        var (c, fail) = await LoadAsync(id);
        if (fail != null) return fail;
        if (!c!.ChangeStatus) return Forbid();
        if (c.Task.Status == TaskOptions.Done) return Back(id, "files");

        c.Task.Status = TaskOptions.Done;

        note = note?.Trim();
        if (note?.Length > 500) note = note[..500];
        var fileCount = await _db.TaskAttachments.CountAsync(a => a.TaskItemId == id);

        var text = $"{c.Me.FullName} turned in this task" +
                   (fileCount > 0 ? $" with {fileCount} file{(fileCount == 1 ? "" : "s")}." : ".") +
                   (string.IsNullOrEmpty(note) ? "" : " Note: " + note);

        _db.TaskComments.Add(new TaskComment
        {
            TaskItemId = id,
            AuthorId = c.Me.Id,
            Body = text,
            IsSystem = true,
            CreatedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        TempData["Message"] = "Task turned in and marked as done.";
        return Back(id, "comments");
    }
}