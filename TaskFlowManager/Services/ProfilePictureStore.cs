using System.Text.RegularExpressions;

namespace TaskFlowManager.Services;

public class ProfilePictureStore
{
    public const long MaxBytes = 2 * 1024 * 1024;   // 2 MB

    private static readonly Regex SafeName = new(@"^[0-9a-f]{32}\.(png|jpg)$", RegexOptions.Compiled);
    private readonly string _root;

    public ProfilePictureStore(IWebHostEnvironment env)
    {
        _root = Path.Combine(env.ContentRootPath, "App_Data", "profile-pictures");
        Directory.CreateDirectory(_root);
    }

    // Looks at the real bytes: returns ".png" or ".jpg", or null if it is neither
    private static string? DetectExtension(byte[] head, int length)
    {
        if (length >= 8 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47
            && head[4] == 0x0D && head[5] == 0x0A && head[6] == 0x1A && head[7] == 0x0A) return ".png";
        if (length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF) return ".jpg";
        return null;
    }

    // Saves the file and returns its new random name, or null if it isn't a PNG or JPG
    public async Task<string?> SaveAsync(IFormFile file)
    {
        await using var input = file.OpenReadStream();
        var head = new byte[8];
        int read = await input.ReadAsync(head, 0, head.Length);

        var ext = DetectExtension(head, read);
        if (ext == null) return null;

        input.Position = 0;
        var name = Guid.NewGuid().ToString("N") + ext;
        await using var output = new FileStream(Path.Combine(_root, name), FileMode.CreateNew);
        await input.CopyToAsync(output);
        return name;
    }

    // Only accepts names we generated, so a crafted value can't leave the folder
    private string? PathFor(string name) => SafeName.IsMatch(name) ? Path.Combine(_root, name) : null;

    public Stream? Open(string name)
    {
        var p = PathFor(name);
        return p != null && File.Exists(p) ? new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    public void Delete(string name)
    {
        var p = PathFor(name);
        if (p != null && File.Exists(p)) File.Delete(p);
    }

    public static string ContentTypeFor(string name) => name.EndsWith(".png") ? "image/png" : "image/jpeg";
}