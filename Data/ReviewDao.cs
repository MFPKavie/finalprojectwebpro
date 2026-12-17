using System.Data.Common;
using PassItOn.Models;

namespace PassItOn.Data;

public class ReviewDao(Db db)
{
    private const string Select = """
        SELECT r.id, r.listing_id, r.reviewer_id, r.rating, r.comment, r.created_at,
               l.title, l.seller_id, s.name AS seller_name, u.name AS reviewer_name
          FROM reviews r
          JOIN listings l ON l.id = r.listing_id
          JOIN users s    ON s.id = l.seller_id
          JOIN users u    ON u.id = r.reviewer_id
        """;

    /// <summary>Only the buyer whose offer was accepted, and only after the listing is sold.</summary>
    public async Task<bool> CanReviewAsync(int listingId, int userId) =>
        await db.ScalarAsync("""
            SELECT COUNT(*) FROM listings l JOIN offers o ON o.listing_id = l.id
             WHERE l.id = @listing AND l.status = 'sold' AND o.buyer_id = @user AND o.status = 'accepted'
            """, ("@listing", listingId), ("@user", userId)) > 0;

    public Task<Review?> FindAsync(int listingId, int reviewerId) =>
        db.QueryOneAsync(Select + " WHERE r.listing_id = @listing AND r.reviewer_id = @reviewer", Map,
            ("@listing", listingId), ("@reviewer", reviewerId));

    public Task<Review?> FindByIdAsync(int id) =>
        db.QueryOneAsync(Select + " WHERE r.id = @id", Map, ("@id", id));

    public Task<List<Review>> FindByListingAsync(int listingId) =>
        db.QueryAsync(Select + " WHERE r.listing_id = @id ORDER BY r.created_at DESC", Map, ("@id", listingId));

    public Task<List<Review>> FindForSellerAsync(int sellerId) =>
        db.QueryAsync(Select + " WHERE l.seller_id = @id ORDER BY r.created_at DESC, r.id DESC", Map, ("@id", sellerId));

    public async Task<(double Average, int Count)> RatingSummaryAsync(int sellerId)
    {
        var rows = await db.QueryAsync("""
            SELECT COALESCE(AVG(r.rating), 0) AS average, COUNT(r.id) AS n
              FROM reviews r JOIN listings l ON l.id = r.listing_id
             WHERE l.seller_id = @id
            """,
            r => (Convert.ToDouble(r["average"]), r.Int("n")), ("@id", sellerId));
        return rows[0];
    }

    public Task<int> CreateAsync(int listingId, int reviewerId, int rating, string? comment) =>
        db.ExecuteAsync("INSERT INTO reviews (listing_id, reviewer_id, rating, comment) VALUES (@listing, @reviewer, @rating, @comment)",
            ("@listing", listingId), ("@reviewer", reviewerId), ("@rating", rating), ("@comment", comment));

    public Task<int> UpdateAsync(int id, int reviewerId, int rating, string? comment) =>
        db.ExecuteAsync("UPDATE reviews SET rating = @rating, comment = @comment WHERE id = @id AND reviewer_id = @reviewer",
            ("@rating", rating), ("@comment", comment), ("@id", id), ("@reviewer", reviewerId));

    public Task<int> DeleteAsync(int id, int reviewerId) =>
        db.ExecuteAsync("DELETE FROM reviews WHERE id = @id AND reviewer_id = @reviewer", ("@id", id), ("@reviewer", reviewerId));

    private static Review Map(DbDataReader r) => new()
    {
        Id = r.Int("id"),
        ListingId = r.Int("listing_id"),
        ReviewerId = r.Int("reviewer_id"),
        Rating = r.Int("rating"),
        Comment = r.Str("comment"),
        CreatedAt = r.Date("created_at"),
        ListingTitle = r.Str("title")!,
        SellerId = r.Int("seller_id"),
        SellerName = r.Str("seller_name")!,
        ReviewerName = r.Str("reviewer_name")!,
    };
}
