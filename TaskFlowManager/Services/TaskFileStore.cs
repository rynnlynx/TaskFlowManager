namespace TaskFlowManager.Services;

public class TaskFileStore
{
    public const long MaxBytes = 10 * 1024 * 1024;   // 10 MB per file
    public const int MaxFilesPerUpload = 5;

    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".csv", ".txt", ".png", ".jpg", ".jpeg"
    };

    private readonly string _root;

    public TaskFileStore(IWebHostEnvironment env)
    {
        _root = Path.Combine(env.ContentRootPath, "App_Data", "task-files");
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(IFormFile file)
    {
        var stored = Guid.NewGuid().ToString("N");   // never use the uploaded name on disk
        await using var fs = new FileStream(Path.Combine(_root, stored), FileMode.CreateNew);
        await file.CopyToAsync(fs);
        return stored;
    }

    // Only accepts names we generated, so a crafted value can't escape the folder
    private string? PathFor(string storedName) =>
        Guid.TryParseExact(storedName, "N", out _) ? Path.Combine(_root, storedName) : null;

    public Stream? Open(string storedName)
    {
        var p = PathFor(storedName);
        return p != null && File.Exists(p)
            ? new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read)
            : null;
    }

    public void Delete(string storedName)
    {
        var p = PathFor(storedName);
        if (p != null && File.Exists(p)) File.Delete(p);
    }
}