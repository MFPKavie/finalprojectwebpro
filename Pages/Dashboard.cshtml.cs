using System.Globalization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PassItOn.Data;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Pages;

public class DashboardModel(ListingDao listings, OfferDao offers, ReviewDao reviews, CategoryDao categories,
                            UserDao users, ReportDao reports) : PageModel
{
    public Dictionary<string, int> ByStatus { get; private set; } = [];
    public string Earned { get; private set; } = "";
    public string Spent { get; private set; } = "";
    public int Bought { get; private set; }
    public int ReviewCount { get; private set; }
    public string AvgRating { get; private set; } = "";

    // the admin overview
    public List<Category> CategoryStats { get; private set; } = [];
    public int MaxCategoryCount { get; private set; } = 1;
    public List<User> ActiveSellers { get; private set; } = [];
    public int OpenReports { get; private set; }

    public async Task OnGetAsync()
    {
        int me = User.Id();
        ByStatus = await listings.CountByStatusAsync(me);
        Earned = Money.Rp(await offers.TotalEarnedAsync(me));
        Spent = Money.Rp(await offers.TotalSpentAsync(me));
        Bought = await offers.CountBoughtAsync(me);
        var (average, count) = await reviews.RatingSummaryAsync(me);
        ReviewCount = count;
        AvgRating = average.ToString("0.0", CultureInfo.InvariantCulture);
        if (User.IsAdmin())
        {
            CategoryStats = await categories.FindAllWithCountsAsync();
            MaxCategoryCount = Math.Max(1, CategoryStats.Select(c => c.ListingCount).DefaultIfEmpty(0).Max());
            ActiveSellers = await users.FindActiveSellersAsync(2);
            OpenReports = await reports.CountOpenAsync();
        }
    }
}
