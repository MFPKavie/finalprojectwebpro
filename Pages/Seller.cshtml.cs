using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages;

/// <summary>A seller's public page: their listings and what buyers said.</summary>
public class SellerModel(UserDao users, ListingDao listings, ReviewDao reviews, WishlistDao wishlist) : PageModel
{
    public User Seller { get; private set; } = null!;
    public List<Listing> Listings { get; private set; } = [];
    public List<Review> Reviews { get; private set; } = [];
    public int ReviewCount { get; private set; }
    public string AvgRating { get; private set; } = "";
    public int AvgStars { get; private set; }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        int? sellerId = Validate.IntBetween(id, 1, int.MaxValue);
        var seller = sellerId == null ? null : await users.FindByIdAsync(sellerId.Value);
        if (seller == null) return NotFound();
        seller.PasswordHash = ""; // never leaves the server
        Seller = seller;
        Listings = await listings.FindBySellerAsync(seller.Id);
        Reviews = await reviews.FindForSellerAsync(seller.Id);
        var (average, count) = await reviews.RatingSummaryAsync(seller.Id);
        ReviewCount = count;
        AvgRating = average.ToString("0.0", CultureInfo.InvariantCulture);
        AvgStars = (int)Math.Round(average, MidpointRounding.AwayFromZero);
        if (User.LoggedIn())
        {
            ViewData["SavedIds"] = await wishlist.ListingIdsAsync(User.Id());
        }
        return Page();
    }
}
