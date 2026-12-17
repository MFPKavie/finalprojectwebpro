using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages.Listings;

/// <summary>/listing/new and /listing/edit?id=: one form for both, with up to four photos.</summary>
// the server accepts 45 MB so a too-big photo reaches Uploads.Check and gets a message, not a broken connection
[RequestSizeLimit(45L * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = 45L * 1024 * 1024)]
public class FormModel(ListingDao listings, PhotoDao photos, CategoryDao categories, Uploads uploads) : PageModel
{
    private const string PriceMessage = "Enter a whole number of rupiah from 0 (free) to 20.000.000.";

    public Models.Listing? Existing { get; private set; }
    public List<Photo> CurrentPhotos { get; private set; } = [];
    public List<Category> Categories { get; private set; } = [];
    public bool Editing => Existing != null;
    public bool ReselectPhotos { get; private set; }

    [BindProperty]
    public ListingInput Input { get; set; } = new();

    [BindProperty(Name = "photos")]
    public List<IFormFile> NewPhotos { get; set; } = [];

    [BindProperty(Name = "removePhoto")]
    public List<int> RemovePhoto { get; set; } = [];

    /// <summary>Only the fields a seller may change: never the seller, the status or the dates.</summary>
    public class ListingInput
    {
        private string _title = "", _description = "", _meetup = "";

        [TextLength(5, 100, ErrorMessage = "Give it a title of 5 to 100 characters.")]
        public string? Title { get => _title; set => _title = Validate.Text(value); }

        [TextLength(10, 2000, ErrorMessage = "Describe it in 10 to 2,000 characters.")]
        public string? Description { get => _description; set => _description = Validate.Text(value); }

        [Required(ErrorMessage = PriceMessage)]
        [Range(0, Money.Max, ErrorMessage = PriceMessage)]
        public int? Price { get; set; }

        [Required(ErrorMessage = "Pick the condition.")]
        public string? ItemCondition { get; set; }

        [Required(ErrorMessage = "Pick a category.")]
        public int? CategoryId { get; set; }

        [TextLength(0, 100, ErrorMessage = "Keep the meetup spot under 100 characters.")]
        public string? MeetupSpot { get => _meetup; set => _meetup = Validate.Text(value); }
    }

    public async Task<IActionResult> OnGetAsync(string mode, string? id)
    {
        if (mode == "edit")
        {
            var result = await LoadOwnListingAsync(id);
            if (result != null) return result;
            Input = new ListingInput
            {
                Title = Existing!.Title,
                Description = Existing.Description,
                Price = Existing.Price,
                ItemCondition = Existing.ItemCondition,
                CategoryId = Existing.CategoryId,
                MeetupSpot = Existing.MeetupSpot,
            };
        }
        else
        {
            Input = new ListingInput { ItemCondition = "good" };
        }
        Categories = await categories.FindAllAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string mode, string? id)
    {
        if (mode == "edit")
        {
            var result = await LoadOwnListingAsync(id);
            if (result != null) return result;
        }
        Categories = await categories.FindAllAsync();

        // rules that need the data, added to the attribute checks already in ModelState
        if (Input.ItemCondition != null && !Models.Listing.Conditions.Contains(Input.ItemCondition))
        {
            ModelState.AddModelError("Input.ItemCondition", "Pick the condition.");
        }
        if (Input.CategoryId != null && Categories.All(c => c.Id != Input.CategoryId))
        {
            ModelState.AddModelError("Input.CategoryId", "Pick a category.");
        }
        var remove = CurrentPhotos.Where(p => RemovePhoto.Contains(p.Id)).ToList();
        var added = NewPhotos.Where(f => f.Length > 0).ToList();
        int total = CurrentPhotos.Count - remove.Count + added.Count;
        if (total < 1)
        {
            ModelState.AddModelError("photos", "Add at least one photo.");
        }
        else if (total > Uploads.MaxFiles)
        {
            ModelState.AddModelError("photos", "A listing can have at most 4 photos.");
        }
        else if (added.Select(Uploads.Check).FirstOrDefault(problem => problem != null) is string problem)
        {
            ModelState.AddModelError("photos", problem + " Use JPEG, PNG or WebP, 2 MB at most.");
        }

        if (!ModelState.IsValid)
        {
            ReselectPhotos = added.Count > 0; // browsers forget chosen files when a form comes back
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }

        var saved = new List<string>();
        foreach (var file in added) saved.Add(await uploads.SaveAsync(file));
        var listing = new Models.Listing
        {
            SellerId = User.Id(),
            CategoryId = Input.CategoryId!.Value,
            Title = Input.Title!,
            Description = Input.Description!,
            Price = Input.Price!.Value,
            ItemCondition = Input.ItemCondition!,
            MeetupSpot = Validate.NullIfEmpty(Input.MeetupSpot!),
        };
        int listingId;
        try
        {
            if (Editing)
            {
                listing.Id = Existing!.Id;
                if (!await listings.UpdateAsync(listing, [.. remove.Select(p => p.Id)], saved))
                {
                    foreach (string name in saved) await uploads.DeleteAsync(name);
                    TempData.FlashError("This listing can no longer be edited.");
                    return Redirect("/listing?id=" + Existing.Id);
                }
                listingId = Existing.Id;
                foreach (var p in remove) await uploads.DeleteAsync(p.FileName);
            }
            else
            {
                listingId = await listings.CreateAsync(listing, saved);
            }
        }
        catch (MySqlException)
        {
            foreach (string name in saved) await uploads.DeleteAsync(name); // no orphan photos
            throw;
        }
        TempData.FlashOk(Editing ? "Changes saved." : "Your listing is on the board.");
        return Redirect("/listing?id=" + listingId);
    }

    /// <summary>Null when the listing is this seller's and can be edited; otherwise the answer to send.</summary>
    private async Task<IActionResult?> LoadOwnListingAsync(string? id)
    {
        int? listingId = Validate.IntBetween(id, 1, int.MaxValue);
        var listing = listingId == null ? null : await listings.FindByIdAsync(listingId.Value);
        if (listing == null) return NotFound();
        if (listing.SellerId != User.Id()) return StatusCode(StatusCodes.Status403Forbidden);
        if (listing.Status == "sold")
        {
            TempData.FlashError("A sold listing can't be edited.");
            return Redirect("/listing?id=" + listing.Id);
        }
        Existing = listing;
        CurrentPhotos = await photos.FindByListingAsync(listing.Id);
        return null;
    }
}
