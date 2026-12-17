using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages.Admin;

public partial class CategoriesModel(CategoryDao categories, ReportDao reports) : PageModel
{
    public List<Category> Categories { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Categories = await categories.FindAllWithCountsAsync();
        ViewData["AdminTab"] = "categories";
        ViewData["OpenReports"] = await reports.CountOpenAsync();
    }

    public Task<IActionResult> OnPostAddAsync(string? name) => ChangeAsync(async () =>
    {
        string text = Validate.Text(name);
        if (!ValidName(text)) return;
        await categories.CreateAsync(text, Slug(text));
        TempData.FlashOk("Category “" + text + "” added.");
    });

    public Task<IActionResult> OnPostRenameAsync(int id, string? name) => ChangeAsync(async () =>
    {
        string text = Validate.Text(name);
        if (!ValidName(text)) return;
        await categories.RenameAsync(id, text, Slug(text));
        TempData.FlashOk("Category renamed to “" + text + "”.");
    });

    public Task<IActionResult> OnPostDeleteAsync(int id) => ChangeAsync(async () =>
    {
        try
        {
            await categories.DeleteAsync(id);
            TempData.FlashOk("Category deleted.");
        }
        catch (MySqlException e) when (Db.IsStillReferenced(e))
        {
            int n = await categories.ListingCountAsync(id);
            TempData.FlashError($"This category still has {n}{(n == 1 ? " listing" : " listings")}. Move or delete them first.");
        }
    });

    /// <summary>Runs one change, turns a duplicate name into a message, and always goes back to the list (PRG).</summary>
    private async Task<IActionResult> ChangeAsync(Func<Task> change)
    {
        try
        {
            await change();
        }
        catch (MySqlException e) when (Db.IsDuplicate(e))
        {
            TempData.FlashError("A category with that name already exists.");
        }
        return Redirect("/admin/categories");
    }

    private bool ValidName(string name)
    {
        if (!Validate.Length(name, 2, 50) || Slug(name) == "")
        {
            TempData.FlashError("A category name needs 2 to 50 characters, with at least one letter or number.");
            return false;
        }
        return true;
    }

    [GeneratedRegex(@"(?<=[\p{IsBasicLatin}\p{IsLatin-1Supplement}\p{IsLatinExtended-A}\p{IsLatinExtended-B}\p{IsLatinExtendedAdditional}])\p{M}+")]
    private static partial Regex LatinAccents();

    [GeneratedRegex(@"[^\p{L}\p{N}\p{M}]+")]
    private static partial Regex NotWordChars();

    /// <summary>"Café & Books" becomes "cafe-books"; Thai vowel and tone marks stay, they are part of the word.</summary>
    public static string Slug(string name)
    {
        string plain = LatinAccents().Replace(name.Normalize(NormalizationForm.FormD), "").Normalize(NormalizationForm.FormC);
        string s = NotWordChars().Replace(plain.ToLower(CultureInfo.InvariantCulture), "-").Trim('-');
        return s.Length > 50 ? s[..50] : s;
    }
}
