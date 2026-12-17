using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace TaskFlowManager.Services;

// Loads "who has a photo" once per page, so lists don't query the database per person
public class AvatarDirectory
{
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;
    private Dictionary<string, string>? _map;

    public AvatarDirectory(ApplicationDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    public async Task<string?> FileForAsync(string? userId)
    {
        if (string.IsNullOrEmpty(userId)) return null;
        _map ??= await LoadAsync();
        return _map.TryGetValue(userId, out var file) ? file : null;
    }

    private async Task<Dictionary<string, string>> LoadAsync()
    {
        var myId = _http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (myId == null) return new();

        var businessId = await _db.Users.Where(u => u.Id == myId)
            .Select(u => u.BusinessId).FirstOrDefaultAsync();

        return await _db.Users
            .Where(u => u.ProfilePicture != null
                        && (u.Id == myId || (businessId != null && u.BusinessId == businessId)))
            .ToDictionaryAsync(u => u.Id, u => u.ProfilePicture!);
    }
}