using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace PassItOn.Util;

/// <summary>Small helpers the pages share.</summary>
public static class WebHelpers
{
    // ---- the logged-in user, read from the claims in the login cookie (Lecture 10) ----
    public static int Id(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out int id) ? id : 0;

    public static bool LoggedIn(this ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    /// <summary>
    /// Puts the user's id, name, role and photo into a new encrypted login cookie. A new cookie replaces
    /// whatever the browser had, so there is no old session to fixate (Lecture 10). The password hash never goes in.
    /// </summary>
    public static Task SignInAsync(this HttpContext http, Models.User user)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("avatar", user.Avatar ?? ""),
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole("admin");

    public static string? Avatar(this ClaimsPrincipal user) =>
        user.FindFirstValue("avatar") is { Length: > 0 } a ? a : null;

    // ---- the flash message: TempData keeps it for exactly one request after a redirect (Lecture 14) ----
    public static void FlashOk(this ITempDataDictionary temp, string message)
    {
        temp["Flash"] = message;
        temp["FlashType"] = "ok";
    }

    public static void FlashError(this ITempDataDictionary temp, string message)
    {
        temp["Flash"] = message;
        temp["FlashType"] = "error";
    }

    /// <summary>The first error for one field, or null: the views show one message per field.</summary>
    public static string? ErrorFor(this ModelStateDictionary state, string key) =>
        state.TryGetValue(key, out var entry) && entry.Errors.Count > 0 ? entry.Errors[0].ErrorMessage : null;

    public static string Initial(string? name) =>
        string.IsNullOrEmpty(name) ? "?" : name.EnumerateRunes().First().ToString().ToUpperInvariant();

    public static string Capitalize(string? s) =>
        string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s[1..];
}
