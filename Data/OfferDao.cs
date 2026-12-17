using System.Data.Common;
using PassItOn.Models;

namespace PassItOn.Data;

public class OfferDao(Db db)
{
    private const string Select = """
        SELECT o.id, o.listing_id, o.buyer_id, o.amount, o.message, o.status, o.created_at,
               l.title, l.status AS listing_status, l.price, l.seller_id,
               s.name AS seller_name, s.line_id AS seller_line_id,
               b.name AS buyer_name,  b.line_id AS buyer_line_id,
               (SELECT p.file_name FROM listing_photos p WHERE p.listing_id = l.id
                 ORDER BY p.sort_order, p.id LIMIT 1) AS cover_photo
          FROM offers o
          JOIN listings l ON l.id = o.listing_id
          JOIN users s    ON s.id = l.seller_id
          JOIN users b    ON b.id = o.buyer_id
        """;

    private const string Order = " ORDER BY (o.status = 'pending') DESC, o.created_at DESC, o.id DESC";

    private const string SoldToBuyer =
        " FROM offers o JOIN listings l ON l.id = o.listing_id WHERE l.status = 'sold' AND o.status = 'accepted'";

    public Task<List<Offer>> FindSentAsync(int buyerId) =>
        db.QueryAsync(Select + " WHERE o.buyer_id = @id" + Order, Map, ("@id", buyerId));

    public Task<List<Offer>> FindReceivedAsync(int sellerId) =>
        db.QueryAsync(Select + " WHERE l.seller_id = @id" + Order, Map, ("@id", sellerId));

    public Task<Offer?> FindByIdAsync(int id) =>
        db.QueryOneAsync(Select + " WHERE o.id = @id", Map, ("@id", id));

    public Task<Offer?> FindLatestAsync(int listingId, int buyerId) =>
        db.QueryOneAsync(Select + " WHERE o.listing_id = @listing AND o.buyer_id = @buyer ORDER BY o.created_at DESC, o.id DESC LIMIT 1",
            Map, ("@listing", listingId), ("@buyer", buyerId));

    public async Task<int> CountPendingAsync(int listingId) =>
        (int)await db.ScalarAsync("SELECT COUNT(*) FROM offers WHERE listing_id = @id AND status = 'pending'", ("@id", listingId));

    public async Task<int> TotalEarnedAsync(int sellerId) =>
        (int)await db.ScalarAsync("SELECT COALESCE(SUM(o.amount), 0)" + SoldToBuyer + " AND l.seller_id = @id", ("@id", sellerId));

    public async Task<int> TotalSpentAsync(int buyerId) =>
        (int)await db.ScalarAsync("SELECT COALESCE(SUM(o.amount), 0)" + SoldToBuyer + " AND o.buyer_id = @id", ("@id", buyerId));

    public async Task<int> CountBoughtAsync(int buyerId) =>
        (int)await db.ScalarAsync("SELECT COUNT(*)" + SoldToBuyer + " AND o.buyer_id = @id", ("@id", buyerId));

    public Task<int> CreateAsync(int listingId, int buyerId, int amount, string? message) =>
        db.ExecuteAsync("INSERT INTO offers (listing_id, buyer_id, amount, message) VALUES (@listing, @buyer, @amount, @message)",
            ("@listing", listingId), ("@buyer", buyerId), ("@amount", amount), ("@message", message));

    public async Task<bool> UpdatePendingAsync(int offerId, int buyerId, int amount, string? message) =>
        await db.ExecuteAsync("UPDATE offers SET amount = @amount, message = @message WHERE id = @id AND buyer_id = @buyer AND status = 'pending'",
            ("@amount", amount), ("@message", message), ("@id", offerId), ("@buyer", buyerId)) == 1;

    public async Task<bool> WithdrawAsync(int offerId, int buyerId) =>
        await db.ExecuteAsync("UPDATE offers SET status = 'withdrawn' WHERE id = @id AND buyer_id = @buyer AND status = 'pending'",
            ("@id", offerId), ("@buyer", buyerId)) == 1;

    public async Task<bool> DeclineAsync(int offerId, int sellerId) =>
        await db.ExecuteAsync("""
            UPDATE offers SET status = 'declined'
             WHERE id = @id AND status = 'pending'
               AND listing_id IN (SELECT id FROM listings WHERE seller_id = @seller)
            """, ("@id", offerId), ("@seller", sellerId)) == 1;

    // one transaction (rule 4); each UPDATE checks its own condition and 0 rows changed means rollback, so two accepts can't both win
    public async Task<bool> AcceptAsync(int offerId, int sellerId)
    {
        await using var con = await db.OpenAsync();
        await using var tx = await con.BeginTransactionAsync();
        object? found;
        await using (var cmd = Db.Command(con, tx, "SELECT listing_id FROM offers WHERE id = @id", ("@id", offerId)))
        {
            found = await cmd.ExecuteScalarAsync();
        }
        if (found == null)
        {
            await tx.RollbackAsync();
            return false;
        }
        int listingId = Convert.ToInt32(found);
        await using (var cmd = Db.Command(con, tx,
                         "UPDATE listings SET status = 'reserved' WHERE id = @listing AND seller_id = @seller AND status = 'available'",
                         ("@listing", listingId), ("@seller", sellerId)))
        {
            if (await cmd.ExecuteNonQueryAsync() != 1)
            {
                await tx.RollbackAsync();
                return false;
            }
        }
        await using (var cmd = Db.Command(con, tx,
                         "UPDATE offers SET status = 'accepted' WHERE id = @id AND status = 'pending'", ("@id", offerId)))
        {
            if (await cmd.ExecuteNonQueryAsync() != 1)
            {
                await tx.RollbackAsync();
                return false;
            }
        }
        await using (var cmd = Db.Command(con, tx,
                         "UPDATE offers SET status = 'declined' WHERE listing_id = @listing AND id <> @id AND status = 'pending'",
                         ("@listing", listingId), ("@id", offerId)))
        {
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return true;
    }

    private static Offer Map(DbDataReader r) => new()
    {
        Id = r.Int("id"),
        ListingId = r.Int("listing_id"),
        BuyerId = r.Int("buyer_id"),
        Amount = r.Int("amount"),
        Message = r.Str("message"),
        Status = r.Str("status")!,
        CreatedAt = r.Date("created_at"),
        ListingTitle = r.Str("title")!,
        ListingStatus = r.Str("listing_status")!,
        ListingPrice = r.Int("price"),
        SellerId = r.Int("seller_id"),
        SellerName = r.Str("seller_name")!,
        SellerLineId = r.Str("seller_line_id"),
        BuyerName = r.Str("buyer_name")!,
        BuyerLineId = r.Str("buyer_line_id"),
        CoverPhoto = r.Str("cover_photo"),
    };
}
