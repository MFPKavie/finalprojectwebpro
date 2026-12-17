using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages;

/// <summary>/review/new?listingId= and /review/edit?id=: the buyer rates the seller after a sale.</summary>
public class ReviewModel(ReviewDao reviews, ListingDao listings) : PageModel
{
    public Listing Listing { get; private set; } = null!;
    public Review? Existing { get; private set; }

    [BindProperty]
    public ReviewInput Input { get; set; } = new();

    public class ReviewInput
    {
        private string _comment = "";

        [Required(ErrorMessage = "Choose 1 to 5 stars.")]
        [Range(1, 5, ErrorMessage = "Choose 1 to 5 stars.")]
        public int? Rating { get; set; }

        [TextLength(0, 500, ErrorMessage = "Keep the comment under 500 characters.")]
        public string? Comment { get => _comment; set => _comment = Validate.Text(value); }
    }

    public async Task<IActionResult> OnGetAsync(string mode, string? listingId, string? id)
    {
        if (mode == "new")
        {
            var result = await LoadReviewableAsync(listingId);
            if (result != null) return result;
            var existing = await reviews.FindAsync(Listing.Id, User.Id());
            if (existing != null)
            {
                TempData.FlashError("You have already reviewed this sale. You can edit your review instead.");
                return Redirect("/review/edit?id=" + existing.Id);
            }
            Input = new ReviewInput { Rating = 5 };
        }
        else
        {
            var result = await LoadOwnReviewAsync(id);
            if (result != null) return result;
            Input = new ReviewInput { Rating = Existing!.Rating, Comment = Existing.Comment };
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string mode, string? listingId, string? id)
    {
        var result = mode == "new" ? await LoadReviewableAsync(listingId) : await LoadOwnReviewAsync(id);
        if (result != null) return result;
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }
        string? comment = Validate.NullIfEmpty(Input.Comment!);
        if (Existing != null)
        {
            await reviews.UpdateAsync(Existing.Id, User.Id(), Input.Rating!.Value, comment);
            TempData.FlashOk("Review updated.");
            return Redirect("/listing?id=" + Listing.Id);
        }
        try
        {
            await reviews.CreateAsync(Listing.Id, User.Id(), Input.Rating!.Value, comment);
            TempData.FlashOk("Thanks! Your review helps other students.");
        }
        catch (MySqlException e) when (Db.IsDuplicate(e))
        {
            TempData.FlashError("You have already reviewed this sale.");
        }
        return Redirect("/listing?id=" + Listing.Id);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string? id)
    {
        var result = await LoadOwnReviewAsync(id);
        if (result != null) return result;
        await reviews.DeleteAsync(Existing!.Id, User.Id());
        TempData.FlashOk("Review deleted.");
        return Redirect("/listing?id=" + Existing.ListingId);
    }

    private async Task<IActionResult?> LoadReviewableAsync(string? listingId)
    {
        int? id = Validate.IntBetween(listingId, 1, int.MaxValue);
        var listing = id == null ? null : await listings.FindByIdAsync(id.Value);
        if (listing == null) return NotFound();
        if (!await reviews.CanReviewAsync(listing.Id, User.Id()))
        {
            TempData.FlashError("Only the buyer can review, after the item is marked sold.");
            return Redirect("/listing?id=" + listing.Id);
        }
        Listing = listing;
        return null;
    }

    private async Task<IActionResult?> LoadOwnReviewAsync(string? reviewId)
    {
        int? id = Validate.IntBetween(reviewId, 1, int.MaxValue);
        var review = id == null ? null : await reviews.FindByIdAsync(id.Value);
        if (review == null) return NotFound();
        if (review.ReviewerId != User.Id()) return StatusCode(StatusCodes.Status403Forbidden);
        Existing = review;
        Listing = (await listings.FindByIdAsync(review.ListingId))!;
        return null;
    }
}
