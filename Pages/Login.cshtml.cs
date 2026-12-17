using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Data;
using PassItOn.Util;

namespace PassItOn.Pages;

public class LoginModel(UserDao users) : PageModel
{
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Password { get; set; }

    /// <summary>Where to go after logging in; only an address on this site is accepted.</summary>
    [BindProperty(SupportsGet = true)] public string? Next { get; set; }

    public string? Error { get; private set; }

    public IActionResult OnGet() => User.LoggedIn() ? Redirect("/") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        Email = Validate.Text(Email).ToLowerInvariant();
        var user = await users.FindByEmailAsync(Email);
        // an unknown email still runs a full PBKDF2 check, so the time taken reveals nothing
        bool passwordOk = Passwords.Verify(Password, user?.PasswordHash ?? Passwords.Dummy);
        if (user == null || !passwordOk)
        {
            Error = "Email or password is incorrect."; // never say which one
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }
        await HttpContext.SignInAsync(user);
        TempData.FlashOk("Welcome back, " + user.Name + ".");
        return LocalRedirect(Url.IsLocalUrl(Next) ? Next! : "/"); // never to another site
    }
}
