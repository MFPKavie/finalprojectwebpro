using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages;

public class WishlistModel(ListingDao listings, WishlistDao wishlist) : PageModel
{
    public List<Listing> Listings { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Listings = await listings.FindSavedByAsync(User.Id());
        ViewData["SavedIds"] = await wishlist.ListingIdsAsync(User.Id());
    }
}
