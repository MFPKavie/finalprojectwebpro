using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages;

[RequestSizeLimit(12L * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = 12L * 1024 * 1024)]
public class ProfileModel(UserDao users, Uploads uploads) : PageModel
{
    public User Profile { get; private set; } = null!;

    [BindProperty]
    public ProfileInput Input { get; set; } = new();

    [BindProperty(Name = "avatar")]
    public List<IFormFile> AvatarFiles { get; set; } = [];

    [BindProperty]
    public bool RemoveAvatar { get; set; }

    /// <summary>The email and role are not here, so a form can't change them.</summary>
    public class ProfileInput
    {
        private string _name = "", _faculty = "", _lineId = "";

        [TextLength(2, 80, ErrorMessage = "Enter your name (2 to 80 characters).")]
        public string? Name { get => _name; set => _name = Validate.Text(value); }

        [TextLength(0, 80, ErrorMessage = "Keep the faculty under 80 characters.")]
        public string? Faculty { get => _faculty; set => _faculty = Validate.Text(value); }

        [RegularExpression("^[A-Za-z0-9._-]{0,40}$", ErrorMessage = "A LINE ID uses letters, numbers, . _ or - (40 at most).")]
        public string? LineId { get => _lineId; set => _lineId = Validate.Text(value); }
    }

    public async Task OnGetAsync()
    {
        Profile = (await users.FindByIdAsync(User.Id()))!;
        Input = new ProfileInput { Name = Profile.Name, Faculty = Profile.Faculty, LineId = Profile.LineId };
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Profile = (await users.FindByIdAsync(User.Id()))!;
        var files = AvatarFiles.Where(f => f.Length > 0).ToList();
        if (files.Count > 1)
        {
            ModelState.AddModelError("avatar", "Choose one photo.");
        }
        else if (files.Count == 1 && Uploads.Check(files[0]) is string problem)
        {
            ModelState.AddModelError("avatar", problem + " Use JPEG, PNG or WebP, 2 MB at most.");
        }
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        string? oldAvatar = Profile.Avatar;
        string? avatar = oldAvatar;
        if (files.Count == 1)
        {
            avatar = await uploads.SaveAsync(files[0]);
        }
        else if (RemoveAvatar)
        {
            avatar = null;
        }
        await users.UpdateProfileAsync(Profile.Id, Input.Name!, Validate.NullIfEmpty(Input.Faculty!),
                                       Validate.NullIfEmpty(Input.LineId!), avatar);
        if (oldAvatar != null && oldAvatar != avatar)
        {
            await uploads.DeleteAsync(oldAvatar);
        }
        // a fresh cookie, so the new name and photo show in the top bar at once
        await HttpContext.SignInAsync((await users.FindByIdAsync(Profile.Id))!);
        TempData.FlashOk("Profile saved.");
        return Redirect("/profile");
    }
}
