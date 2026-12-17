using System.Globalization;
using PassItOn.Util;

namespace PassItOn.Models;

// plain classes the pages read; the labels are worked out here so every view writes them the same way

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string? Faculty { get; set; }
    public string? LineId { get; set; }
    public string? Avatar { get; set; }
    public string Role { get; set; } = "student";
    public DateTime CreatedAt { get; set; }
    public int ListingCount { get; set; }
    public int SoldCount { get; set; }

    public bool IsAdmin => Role == "admin";
    public string Initial => WebHelpers.Initial(Name);
    public string SinceText => CreatedAt.ToString("MMM yyyy", CultureInfo.InvariantCulture);
}

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public int ListingCount { get; set; }
    public int AvailableCount { get; set; }
    public int SoldCount { get; set; }
}

public class Listing
{
    public int Id { get; set; }
    public int SellerId { get; set; }
    public string SellerName { get; set; } = "";
    public string? SellerFaculty { get; set; }
    public string? SellerAvatar { get; set; }
    public DateTime SellerSince { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public string CategorySlug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int Price { get; set; }
    public string ItemCondition { get; set; } = "";
    public string Status { get; set; } = "";
    public string? MeetupSpot { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CoverPhoto { get; set; }

    public string PriceNumber => Money.Number(Price);
    public string StatusLabel => WebHelpers.Capitalize(Status);
    public string PostedText => CreatedAt.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
    public string SellerSinceText => SellerSince.ToString("MMM yyyy", CultureInfo.InvariantCulture);
    public string SellerInitial => WebHelpers.Initial(SellerName);
    public string ConditionLabel => ConditionName(ItemCondition);

    public static readonly string[] Conditions = ["new", "like_new", "good", "fair"];

    public static string ConditionName(string condition) => condition switch
    {
        "new" => "New",
        "like_new" => "Like new",
        "good" => "Good",
        "fair" => "Fair",
        _ => condition,
    };
}

public class ListingFilter
{
    public string Q { get; set; } = "";
    public string Category { get; set; } = "";
    public string Condition { get; set; } = "";
    public int? MinPrice { get; set; }
    public int? MaxPrice { get; set; }
    public string Sort { get; set; } = "newest";

    public bool Active => Q != "" || Category != "" || Condition != "" || MinPrice != null || MaxPrice != null;
}

public record Photo(int Id, int ListingId, string FileName, int SortOrder);

public class Offer
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string ListingTitle { get; set; } = "";
    public string ListingStatus { get; set; } = "";
    public int ListingPrice { get; set; }
    public string? CoverPhoto { get; set; }
    public int SellerId { get; set; }
    public string SellerName { get; set; } = "";
    public string? SellerLineId { get; set; }
    public int BuyerId { get; set; }
    public string BuyerName { get; set; } = "";
    public string? BuyerLineId { get; set; }
    public int Amount { get; set; }
    public string? Message { get; set; }
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public string AmountText => Money.Rp(Amount);
    public string ListingPriceText => Money.Price(ListingPrice);
    public string StatusLabel => WebHelpers.Capitalize(Status);
    public string CreatedText => CreatedAt.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
}

public class Review
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string ListingTitle { get; set; } = "";
    public int SellerId { get; set; }
    public string SellerName { get; set; } = "";
    public int ReviewerId { get; set; }
    public string ReviewerName { get; set; } = "";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }

    public string Stars => new string('★', Rating) + new string('☆', 5 - Rating);
    public string CreatedText => CreatedAt.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}

public class Report
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string ListingTitle { get; set; } = "";
    public string ListingStatus { get; set; } = "";
    public string SellerName { get; set; } = "";
    public int ReporterId { get; set; }
    public string ReporterName { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public string CreatedText => CreatedAt.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
    public string StatusLabel => WebHelpers.Capitalize(Status);
}
