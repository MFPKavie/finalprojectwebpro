using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages;

/// <summary>The home page (/) and the search page (/listings): the same board, two looks.</summary>
public class IndexModel(ListingDao listings, CategoryDao categories, WishlistDao wishlist) : PageModel
{
    public const int PageSize = 12;
    private static readonly string[] Sorts = ["newest", "price_asc", "price_desc"];

    public bool Home { get; private set; }
    public ListingFilter Filter { get; private set; } = new();
    public List<Listing> Listings { get; private set; } = [];
    public List<Category> Categories { get; private set; } = [];
    public int Total { get; private set; }
    public int PageNo { get; private set; }
    public int Pages { get; private set; }

    public async Task OnGetAsync(string? q, string? category, string? condition, string? min, string? max,
                                 string? sort, string? page)
    {
        Home = Request.Path == "/";
        Categories = await categories.FindAllAsync();
        if (!Home)
        {
            Filter = ReadFilter(q, category, condition, min, max, sort);
        }
        Total = await listings.CountAsync(Filter);
        Pages = Math.Max(1, (Total + PageSize - 1) / PageSize);
        PageNo = Math.Min(int.TryParse(page, out int p) ? Math.Max(1, p) : 1, Pages);
        Listings = await listings.FindAsync(Filter, PageSize, (PageNo - 1) * PageSize);
        if (User.LoggedIn())
        {
            ViewData["SavedIds"] = await wishlist.ListingIdsAsync(User.Id());
        }
    }

    private ListingFilter ReadFilter(string? q, string? category, string? condition, string? min, string? max, string? sort)
    {
        var f = new ListingFilter();
        string text = Validate.Text(q);
        f.Q = text.Length > 100 ? text[..100] : text;
        string cat = Validate.Text(category);
        if (Categories.Any(c => c.Slug == cat)) f.Category = cat;
        string cond = Validate.Text(condition);
        if (Listing.Conditions.Contains(cond)) f.Condition = cond;
        int? lo = Validate.IntBetween(min, 0, Money.Max);
        int? hi = Validate.IntBetween(max, 0, Money.Max);
        if (lo != null && hi != null && lo > hi) (lo, hi) = (hi, lo);
        f.MinPrice = lo;
        f.MaxPrice = hi;
        string s = Validate.Text(sort);
        if (Sorts.Contains(s)) f.Sort = s;
        return f;
    }

    /// <summary>The current filter as a query string for the pager links, e.g. "q=lamp&amp;sort=price_asc&amp;".</summary>
    public string FilterQuery()
    {
        var parts = new List<string>();
        void Add(string name, string value)
        {
            if (value != "") parts.Add(name + "=" + Uri.EscapeDataString(value));
        }
        Add("q", Filter.Q);
        Add("category", Filter.Category);
        Add("condition", Filter.Condition);
        Add("min", Filter.MinPrice?.ToString() ?? "");
        Add("max", Filter.MaxPrice?.ToString() ?? "");
        Add("sort", Filter.Sort == "newest" ? "" : Filter.Sort);
        return string.Concat(parts.Select(p => p + "&"));
    }
}
