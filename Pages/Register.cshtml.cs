using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using PassItOn.Data;
using PassItOn.Util;

namespace PassItOn.Pages;

public class RegisterModel(UserDao users) : PageModel
{
    private const string EmailTaken = "This email already has an account. Try logging in.";

    [BindProperty]
    public RegisterInput Input { get; set; } = new();

    /// <summary>Name, email, password and faculty only: a posted Role field has nowhere to go (no overposting).</summary>
    public class RegisterInput
    {
        private string _name = "", _email = "", _faculty = "";

        [TextLength(2, 80, ErrorMessage = "Enter your name (2 to 80 characters).")]
        public string? Name { get => _name; set => _name = Validate.Text(value); }

        public string? Email { get => _email; set => _email = Validate.Text(value).ToLowerInvariant(); }

        [TextLength(8, 128, ErrorMessage = "Use at least 8 characters.")]
        public string? Password { get; set; }

        [TextLength(0, 80, ErrorMessage = "Keep the faculty under 80 characters.")]
        public string? Faculty { get => _faculty; set => _faculty = Validate.Text(value); }
    }

    public IActionResult OnGet() => User.LoggedIn() ? Redirect("/") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        string email = Input.Email!;
        if (!Validate.IsEmail(email))
        {
            ModelState.AddModelError("Input.Email", "Enter a valid email address.");
        }
        else if (await users.EmailExistsAsync(email))
        {
            ModelState.AddModelError("Input.Email", EmailTaken);
        }
        if (ModelState.IsValid)
        {
            try
            {
                await users.CreateAsync(Input.Name!, email, Passwords.Hash(Input.Password!), Validate.NullIfEmpty(Input.Faculty!));
            }
            catch (MySqlException e) when (Db.IsDuplicate(e))
            {
                ModelState.AddModelError("Input.Email", EmailTaken); // someone signed up with it a moment ago
            }
        }
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }
        TempData.FlashOk("Account created. Log in with your email and password.");
        return Redirect("/login");
    }
}
