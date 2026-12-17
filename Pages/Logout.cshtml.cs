using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Util;

namespace PassItOn.Pages;

/// <summary>Logging out is a POST with the anti-forgery token, so another site can't log anyone out.</summary>
public class LogoutModel : PageModel
{
    public IActionResult OnGet() => Redirect("/");

    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync();
        TempData.FlashOk("You are logged out. See you around campus.");
        return Redirect("/");
    }
}
