using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages.Listings;

/// <summary>
/// One listing (/listing?id=). Anyone may read it; the POST handlers below each need a login,
/// because the page itself is public (Lecture 16: protect the action, not just the link).
/// </summary>
public class DetailModel(ListingDao listings, PhotoDao photos, OfferDao offers, WishlistDao wishlist,
                         ReviewDao reviews, ReportDao reports, Uploads uploads) : PageModel
{
    private const string AmountMessage = "Offer a whole number of rupiah from 1 to 20.000.000.";

    // allowed status moves: available -> reserved -> sold, or reserved -> back to available
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        ["available"] = ["reserved"],
        ["reserved"] = ["sold", "available"],
        ["sold"] = [],
    };

    public Models.Listing Listing { get; private set; } = null!;
    public List<Photo> Photos { get; private set; } = [];
    public int SaveCount { get; private set; }
    public List<Review> Reviews { get; private set; } = [];
    public int PendingOffers { get; private set; }
    public Offer? MyOffer { get; private set; }
    public bool Saved { get; private set; }
    public bool CanReview { get; private set; }
    public Review? MyReview { get; private set; }

    /// <summary>The offer form; only Amount and Message can be posted (no overposting).</summary>
    [BindProperty]
    public OfferInput Offer { get; set; } = new();

    public class OfferInput
    {
        [Required(ErrorMessage = AmountMessage)]
        [Range(1, Money.Max, ErrorMessage = AmountMessage)]
        public int? Amount { get; set; }

        private string _message = "";

        [TextLength(0, 300, ErrorMessage = "Keep the message under 300 characters.")]
        public string? Message { get => _message; set => _message = Validate.Text(value); }
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        if (!int.TryParse(id, out int listingId) || !await LoadAsync(listingId)) return NotFound();
        if (MyOffer?.Status == "pending")
        {
            Offer = new OfferInput { Amount = MyOffer.Amount, Message = MyOffer.Message };
        }
        else
        {
            Offer = new OfferInput { Amount = Listing.Price > 0 ? Listing.Price : 1 };
        }
        return Page();
    }

    private async Task<bool> LoadAsync(int id)
    {
        var listing = await listings.FindByIdAsync(id);
        if (listing == null) return false;
        Listing = listing;
        Photos = await photos.FindByListingAsync(id);
        SaveCount = await wishlist.CountAsync(id);
        if (listing.Status == "sold")
        {
            Reviews = await reviews.FindByListingAsync(id);
        }
        if (User.LoggedIn())
        {
            int me = User.Id();
            if (me == listing.SellerId)
            {
                PendingOffers = await offers.CountPendingAsync(id);
            }
            else
            {
                MyOffer = await offers.FindLatestAsync(id, me);
                Saved = (await wishlist.ListingIdsAsync(me)).Contains(id);
                if (await reviews.CanReviewAsync(id, me))
                {
                    CanReview = true;
                    MyReview = await reviews.FindAsync(id, me);
                }
            }
        }
        return true;
    }

    private RedirectResult Back(int id) => Redirect("/listing?id=" + id);

    // ---- offers: a new one, or a change to the buyer's pending one ----
    public async Task<IActionResult> OnPostOfferAsync(int id, int? offerId)
    {
        if (!User.LoggedIn()) return Challenge();
        int me = User.Id();
        if (offerId != null)
        {
            var offer = await offers.FindByIdAsync(offerId.Value);
            if (offer == null) return NotFound();
            if (offer.BuyerId != me) return StatusCode(StatusCodes.Status403Forbidden);
            if (!ModelState.IsValid) return await ShowAgainAsync(offer.ListingId);
            if (await offers.UpdatePendingAsync(offer.Id, me, Offer.Amount!.Value, Validate.NullIfEmpty(Offer.Message!)))
            {
                TempData.FlashOk("Your offer is now " + Money.Rp(Offer.Amount.Value) + ".");
            }
            else
            {
                TempData.FlashError("That offer can't be changed any more.");
            }
            return Back(offer.ListingId);
        }

        var listing = await listings.FindByIdAsync(id);
        if (listing == null) return NotFound();
        if (listing.SellerId == me)
        {
            TempData.FlashError("You can't make an offer on your own listing.");
            return Back(id);
        }
        if (listing.Status != "available")
        {
            TempData.FlashError("This item is no longer available for offers.");
            return Back(id);
        }
        if (!ModelState.IsValid) return await ShowAgainAsync(id);
        int amount = Offer.Amount!.Value;
        string? message = Validate.NullIfEmpty(Offer.Message!);
        var latest = await offers.FindLatestAsync(id, me);
        if (latest?.Status == "pending")
        {
            await offers.UpdatePendingAsync(latest.Id, me, amount, message);
            TempData.FlashOk("You already had an offer here, so it was updated to " + Money.Rp(amount) + ".");
        }
        else
        {
            await offers.CreateAsync(id, me, amount, message);
            TempData.FlashOk("Offer sent. The seller will see it in their offers.");
        }
        return Back(id);
    }

    /// <summary>The page again with the offer form's errors; the typed values come back from ModelState.</summary>
    private async Task<IActionResult> ShowAgainAsync(int listingId)
    {
        if (!await LoadAsync(listingId)) return NotFound();
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Page();
    }

    // ---- the seller's buttons ----
    public async Task<IActionResult> OnPostStatusAsync(int id, string? to)
    {
        if (!User.LoggedIn()) return Challenge();
        var listing = await listings.FindByIdAsync(id);
        if (listing == null) return NotFound();
        if (listing.SellerId != User.Id()) return StatusCode(StatusCodes.Status403Forbidden);
        string target = Validate.Text(to);
        if (!Allowed.GetValueOrDefault(listing.Status, []).Contains(target))
        {
            TempData.FlashError("That status change is not possible.");
        }
        else if (!await listings.ChangeStatusAsync(id, User.Id(), listing.Status, target))
        {
            TempData.FlashError("The listing changed meanwhile. Please try again.");
        }
        else
        {
            TempData.FlashOk(target switch
            {
                "reserved" => "Marked as reserved.",
                "sold" => "Marked as sold. Nice one!",
                _ => "Back on the board as available.",
            });
        }
        return Back(id);
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (!User.LoggedIn()) return Challenge();
        var listing = await listings.FindByIdAsync(id);
        if (listing == null) return NotFound();
        if (listing.SellerId != User.Id()) return StatusCode(StatusCodes.Status403Forbidden);
        if (listing.Status == "sold")
        {
            TempData.FlashError("A sold listing can't be deleted.");
            return Back(id);
        }
        var listingPhotos = await photos.FindByListingAsync(id);
        try
        {
            if (await listings.DeleteAsync(id, User.Id()) == 0)
            {
                TempData.FlashError("This listing could not be deleted.");
                return Back(id);
            }
        }
        catch (MySqlException e) when (Db.IsStillReferenced(e))
        {
            TempData.FlashError("This listing has a review, so it can't be deleted.");
            return Back(id);
        }
        foreach (var p in listingPhotos) await uploads.DeleteAsync(p.FileName);
        TempData.FlashOk("“" + listing.Title + "” was taken off the board.");
        return Redirect("/");
    }

    // ---- anyone but the seller may report it ----
    public async Task<IActionResult> OnPostReportAsync(int id, string? reason)
    {
        if (!User.LoggedIn()) return Challenge();
        var listing = await listings.FindByIdAsync(id);
        if (listing == null) return NotFound();
        string text = Validate.Text(reason);
        if (listing.SellerId == User.Id())
        {
            TempData.FlashError("You can't report your own listing.");
        }
        else if (!Validate.Length(text, 5, 300))
        {
            TempData.FlashError("Tell us what is wrong in 5 to 300 characters.");
        }
        else if (await reports.HasOpenAsync(id, User.Id()))
        {
            TempData.FlashError("You already reported this listing. An admin will look at it soon.");
        }
        else
        {
            await reports.CreateAsync(id, User.Id(), text);
            TempData.FlashOk("Thanks for the report. An admin will look at it.");
        }
        return Back(id);
    }
}
