using System.Data.Common;
using PassItOn.Models;

namespace PassItOn.Data;

public class ReportDao(Db db)
{
    private const string Select = """
        SELECT r.id, r.listing_id, r.reporter_id, r.reason, r.status, r.created_at,
               l.title, l.status AS listing_status, s.name AS seller_name, u.name AS reporter_name
          FROM reports r
          JOIN listings l ON l.id = r.listing_id
          JOIN users s    ON s.id = l.seller_id
          JOIN users u    ON u.id = r.reporter_id
        """;

    public Task<int> CreateAsync(int listingId, int reporterId, string reason) =>
        db.ExecuteAsync("INSERT INTO reports (listing_id, reporter_id, reason) VALUES (@listing, @reporter, @reason)",
            ("@listing", listingId), ("@reporter", reporterId), ("@reason", reason));

    public async Task<bool> HasOpenAsync(int listingId, int reporterId) =>
        await db.ScalarAsync("SELECT COUNT(*) FROM reports WHERE listing_id = @listing AND reporter_id = @reporter AND status = 'open'",
            ("@listing", listingId), ("@reporter", reporterId)) > 0;

    public Task<List<Report>> FindAllAsync() =>
        db.QueryAsync(Select + " ORDER BY (r.status = 'open') DESC, r.created_at DESC, r.id DESC", Map);

    public Task<Report?> FindByIdAsync(int id) =>
        db.QueryOneAsync(Select + " WHERE r.id = @id", Map, ("@id", id));

    public async Task<bool> DismissAsync(int id) =>
        await db.ExecuteAsync("UPDATE reports SET status = 'dismissed' WHERE id = @id AND status = 'open'", ("@id", id)) == 1;

    public async Task<int> CountOpenAsync() =>
        (int)await db.ScalarAsync("SELECT COUNT(*) FROM reports WHERE status = 'open'");

    private static Report Map(DbDataReader r) => new()
    {
        Id = r.Int("id"),
        ListingId = r.Int("listing_id"),
        ReporterId = r.Int("reporter_id"),
        Reason = r.Str("reason")!,
        Status = r.Str("status")!,
        CreatedAt = r.Date("created_at"),
        ListingTitle = r.Str("title")!,
        ListingStatus = r.Str("listing_status")!,
        SellerName = r.Str("seller_name")!,
        ReporterName = r.Str("reporter_name")!,
    };
}
