using Microsoft.AspNetCore.Mvc;
using TaskFlowManager.Services;
using TaskFlowManager.ViewModels;

namespace TaskFlowManager.ViewComponents;

public class AvatarViewComponent : ViewComponent
{
    private readonly AvatarDirectory _avatars;

    public AvatarViewComponent(AvatarDirectory avatars) => _avatars = avatars;

    // size: xs, sm, md, lg, xl
    public async Task<IViewComponentResult> InvokeAsync(string? userId, string? name, string size = "md")
    {
        if (string.IsNullOrEmpty(userId)) return Content(string.Empty);   // e.g. "Unassigned"

        var file = await _avatars.FileForAsync(userId);
        var initial = string.IsNullOrWhiteSpace(name) ? "?" : name.Trim().Substring(0, 1).ToUpper();
        return View(new AvatarViewModel(userId, file, initial, size));
    }
}