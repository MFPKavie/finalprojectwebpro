using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages;

/// <summary>Offers received (as a seller) and sent (as a buyer), with accept, decline and withdraw.</summary>
public class OffersModel(OfferDao offers) : PageModel
{
    public bool Received { get; private set; }
    public List<Offer> List { get; private set; } = [];
    public int ReceivedPending { get; private set; }
    public int SentPending { get; private set; }

    public async Task OnGetAsync(string? tab)
    {
        Received = tab != "sent";
        var received = await offers.FindReceivedAsync(User.Id());
        var sent = await offers.FindSentAsync(User.Id());
        List = Received ? received : sent;
        ReceivedPending = received.Count(o => o.Status == "pending");
        SentPending = sent.Count(o => o.Status == "pending");
    }

    public async Task<IActionResult> OnPostAcceptAsync(int offerId)
    {
        var offer = await offers.FindByIdAsync(offerId);
        if (offer == null) return NotFound();
        if (offer.SellerId != User.Id()) return StatusCode(StatusCodes.Status403Forbidden);
        if (await offers.AcceptAsync(offer.Id, User.Id()))
        {
            TempData.FlashOk($"You accepted {offer.BuyerName}'s offer of {offer.AmountText}. The listing is reserved and other offers were declined.");
        }
        else
        {
            TempData.FlashError("That offer can't be accepted any more.");
        }
        return Redirect("/offers?tab=received");
    }

    public async Task<IActionResult> OnPostDeclineAsync(int offerId)
    {
        var offer = await offers.FindByIdAsync(offerId);
        if (offer == null) return NotFound();
        if (offer.SellerId != User.Id()) return StatusCode(StatusCodes.Status403Forbidden);
        if (await offers.DeclineAsync(offer.Id, User.Id()))
        {
            TempData.FlashOk("Offer declined.");
        }
        else
        {
            TempData.FlashError("That offer can't be declined any more.");
        }
        return Redirect("/offers?tab=received");
    }

    /// <summary>Used from the listing page and from this page; "from=inbox" brings the buyer back here.</summary>
    public async Task<IActionResult> OnPostWithdrawAsync(int offerId, string? from)
    {
        var offer = await offers.FindByIdAsync(offerId);
        if (offer == null) return NotFound();
        if (offer.BuyerId != User.Id()) return StatusCode(StatusCodes.Status403Forbidden);
        if (await offers.WithdrawAsync(offer.Id, User.Id()))
        {
            TempData.FlashOk("Offer withdrawn.");
        }
        else
        {
            TempData.FlashError("That offer can't be withdrawn any more.");
        }
        return Redirect(from == "inbox" ? "/offers?tab=sent" : "/listing?id=" + offer.ListingId);
    }
}
