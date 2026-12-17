using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages.Admin;

/// <summary>The report queue. The whole /Admin folder needs the Admin policy (Program.cs).</summary>
public class ReportsModel(ReportDao reports, ListingDao listings, PhotoDao photos, Uploads uploads) : PageModel
{
    public List<Report> Reports { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Reports = await reports.FindAllAsync();
        ViewData["AdminTab"] = "reports";
        ViewData["OpenReports"] = Reports.Count(r => r.Status == "open");
    }

    public async Task<IActionResult> OnPostDismissAsync(int id)
    {
        var report = await reports.FindByIdAsync(id);
        if (report == null) return NotFound();
        if (await reports.DismissAsync(report.Id))
        {
            TempData.FlashOk("Report dismissed. The listing stays up.");
        }
        else
        {
            TempData.FlashError("That report is already closed.");
        }
        return Redirect("/admin/reports");
    }

    public async Task<IActionResult> OnPostRemoveAsync(int id)
    {
        var report = await reports.FindByIdAsync(id);
        if (report == null) return NotFound();
        var listingPhotos = await photos.FindByListingAsync(report.ListingId);
        try
        {
            if (await listings.AdminDeleteAsync(report.ListingId) == 1)
            {
                foreach (var p in listingPhotos) await uploads.DeleteAsync(p.FileName);
                TempData.FlashOk("“" + report.ListingTitle + "” was removed, and its reports were closed.");
            }
            else
            {
                TempData.FlashError("That listing is already gone.");
            }
        }
        catch (MySqlException e) when (Db.IsStillReferenced(e))
        {
            TempData.FlashError("This listing has a buyer's review, so it can't be removed. Dismiss the report instead.");
        }
        return Redirect("/admin/reports");
    }
}
