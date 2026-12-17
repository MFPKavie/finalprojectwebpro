using System.Data.Common;
using MySqlConnector;
using PassItOn.Models;
using PassItOn.Util;

namespace PassItOn.Data;

public class ListingDao(Db db)
{
    private const string Select = """
        SELECT l.id, l.seller_id, l.category_id, l.title, l.description, l.price, l.item_condition,
               l.status, l.meetup_spot, l.created_at,
               u.name AS seller_name, u.faculty AS seller_faculty, u.created_at AS seller_since, u.avatar AS seller_avatar,
               c.name AS category_name, c.slug AS category_slug,
               (SELECT p.file_name FROM listing_photos p WHERE p.listing_id = l.id
                 ORDER BY p.sort_order, p.id LIMIT 1) AS cover_photo
          FROM listings l
          JOIN users u      ON u.id = l.seller_id
          JOIN categories c ON c.id = l.category_id
        """;

    private const string Where = """

         WHERE (@q = '' OR l.title LIKE @like ESCAPE '!' OR l.description LIKE @like ESCAPE '!')
           AND (@category = '' OR c.slug = @category)
           AND (@condition = '' OR l.item_condition = @condition)
           AND l.price BETWEEN @min AND @max
        """;

    // ORDER BY cannot take a parameter, so user input only picks one of these fixed strings
    private static readonly Dictionary<string, string> OrderBy = new()
    {
        ["newest"] = " ORDER BY l.created_at DESC, l.id DESC",
        ["price_asc"] = " ORDER BY l.price ASC, l.id DESC",
        ["price_desc"] = " ORDER BY l.price DESC, l.id DESC",
    };

    public Task<List<Listing>> FindAsync(ListingFilter f, int limit, int offset) =>
        db.QueryAsync(Select + Where + OrderBy.GetValueOrDefault(f.Sort, OrderBy["newest"]) + " LIMIT @limit OFFSET @offset",
            Map, [.. FilterArgs(f), ("@limit", limit), ("@offset", offset)]);

    public async Task<int> CountAsync(ListingFilter f) =>
        (int)await db.ScalarAsync("SELECT COUNT(*) FROM listings l JOIN categories c ON c.id = l.category_id" + Where,
            FilterArgs(f));

    private static (string, object?)[] FilterArgs(ListingFilter f)
    {
        // escape % and _ so a search treats them as plain characters (ESCAPE '!')
        string like = "%" + f.Q.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
        return
        [
            ("@q", f.Q), ("@like", like), ("@category", f.Category), ("@condition", f.Condition),
            ("@min", f.MinPrice ?? 0), ("@max", f.MaxPrice ?? Money.Max),
        ];
    }

    public Task<List<Listing>> FindBySellerAsync(int sellerId) =>
        db.QueryAsync(Select + " WHERE l.seller_id = @id ORDER BY (l.status = 'available') DESC, l.created_at DESC, l.id DESC",
            Map, ("@id", sellerId));

    public Task<List<Listing>> FindSavedByAsync(int userId) =>
        db.QueryAsync(Select + " JOIN wishlist w ON w.listing_id = l.id WHERE w.user_id = @id ORDER BY w.created_at DESC, l.id DESC",
            Map, ("@id", userId));

    public Task<Listing?> FindByIdAsync(int id) =>
        db.QueryOneAsync(Select + " WHERE l.id = @id", Map, ("@id", id));

    public async Task<Dictionary<string, int>> CountByStatusAsync(int sellerId)
    {
        var counts = new Dictionary<string, int> { ["available"] = 0, ["reserved"] = 0, ["sold"] = 0 };
        var rows = await db.QueryAsync("SELECT status, COUNT(*) AS n FROM listings WHERE seller_id = @id GROUP BY status",
            r => (Status: r.Str("status")!, N: r.Int("n")), ("@id", sellerId));
        foreach (var (status, n) in rows) counts[status] = n;
        return counts;
    }

    public Task<int> AdminDeleteAsync(int id) =>
        db.ExecuteAsync("DELETE FROM listings WHERE id = @id", ("@id", id));

    public Task<int> DeleteAsync(int id, int sellerId) =>
        db.ExecuteAsync("DELETE FROM listings WHERE id = @id AND seller_id = @seller AND status <> 'sold'",
            ("@id", id), ("@seller", sellerId));

    /// <summary>The listing and its photos in one transaction: both are saved, or neither.</summary>
    public async Task<int> CreateAsync(Listing l, List<string> photoNames)
    {
        await using var con = await db.OpenAsync();
        await using var tx = await con.BeginTransactionAsync();
        int id;
        await using (var cmd = Db.Command(con, tx, """
            INSERT INTO listings (seller_id, category_id, title, description, price, item_condition, meetup_spot)
            VALUES (@seller, @category, @title, @description, @price, @condition, @meetup)
            """,
            ("@seller", l.SellerId), ("@category", l.CategoryId), ("@title", l.Title), ("@description", l.Description),
            ("@price", l.Price), ("@condition", l.ItemCondition), ("@meetup", l.MeetupSpot)))
        {
            await cmd.ExecuteNonQueryAsync();
            id = (int)cmd.LastInsertedId;
        }
        await InsertPhotosAsync(con, tx, id, photoNames, 0);
        await tx.CommitAsync(); // leaving without a commit (an exception) rolls the transaction back
        return id;
    }

    /// <summary>False when the listing is not this seller's or is sold; then nothing changes.</summary>
    public async Task<bool> UpdateAsync(Listing l, List<int> removePhotoIds, List<string> newPhotoNames)
    {
        await using var con = await db.OpenAsync();
        await using var tx = await con.BeginTransactionAsync();
        await using (var cmd = Db.Command(con, tx, """
            UPDATE listings SET category_id = @category, title = @title, description = @description, price = @price,
                   item_condition = @condition, meetup_spot = @meetup
             WHERE id = @id AND seller_id = @seller AND status <> 'sold'
            """,
            ("@category", l.CategoryId), ("@title", l.Title), ("@description", l.Description), ("@price", l.Price),
            ("@condition", l.ItemCondition), ("@meetup", l.MeetupSpot), ("@id", l.Id), ("@seller", l.SellerId)))
        {
            if (await cmd.ExecuteNonQueryAsync() == 0)
            {
                await tx.RollbackAsync();
                return false;
            }
        }
        foreach (int photoId in removePhotoIds)
        {
            await using var cmd = Db.Command(con, tx, "DELETE FROM listing_photos WHERE id = @photo AND listing_id = @id",
                ("@photo", photoId), ("@id", l.Id));
            await cmd.ExecuteNonQueryAsync();
        }
        int nextOrder;
        await using (var cmd = Db.Command(con, tx,
                         "SELECT COALESCE(MAX(sort_order) + 1, 0) FROM listing_photos WHERE listing_id = @id", ("@id", l.Id)))
        {
            nextOrder = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }
        await InsertPhotosAsync(con, tx, l.Id, newPhotoNames, nextOrder);
        await tx.CommitAsync();
        return true;
    }

    public async Task<bool> ChangeStatusAsync(int id, int sellerId, string from, string to)
    {
        await using var con = await db.OpenAsync();
        await using var tx = await con.BeginTransactionAsync();
        await using (var cmd = Db.Command(con, tx,
                         "UPDATE listings SET status = @to WHERE id = @id AND seller_id = @seller AND status = @from",
                         ("@to", to), ("@id", id), ("@seller", sellerId), ("@from", from)))
        {
            if (await cmd.ExecuteNonQueryAsync() == 0)
            {
                await tx.RollbackAsync();
                return false;
            }
        }
        // business rule 5: back to available declines the accepted offer
        if (from == "reserved" && to == "available")
        {
            await using var cmd = Db.Command(con, tx,
                "UPDATE offers SET status = 'declined' WHERE listing_id = @id AND status = 'accepted'", ("@id", id));
            await cmd.ExecuteNonQueryAsync();
        }
        // a listing that is reserved or sold by hand can't take the offers still waiting on it
        if (to is "reserved" or "sold")
        {
            await using var cmd = Db.Command(con, tx,
                "UPDATE offers SET status = 'declined' WHERE listing_id = @id AND status = 'pending'", ("@id", id));
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return true;
    }

    private static async Task InsertPhotosAsync(MySqlConnection con, MySqlTransaction tx, int listingId,
                                                List<string> names, int start)
    {
        int order = start;
        foreach (string name in names)
        {
            await using var cmd = Db.Command(con, tx,
                "INSERT INTO listing_photos (listing_id, file_name, sort_order) VALUES (@id, @name, @order)",
                ("@id", listingId), ("@name", name), ("@order", order++));
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static Listing Map(DbDataReader r) => new()
    {
        Id = r.Int("id"),
        SellerId = r.Int("seller_id"),
        CategoryId = r.Int("category_id"),
        Title = r.Str("title")!,
        Description = r.Str("description")!,
        Price = r.Int("price"),
        ItemCondition = r.Str("item_condition")!,
        Status = r.Str("status")!,
        MeetupSpot = r.Str("meetup_spot"),
        CreatedAt = r.Date("created_at"),
        SellerName = r.Str("seller_name")!,
        SellerFaculty = r.Str("seller_faculty"),
        SellerAvatar = r.Str("seller_avatar"),
        SellerSince = r.Date("seller_since"),
        CategoryName = r.Str("category_name")!,
        CategorySlug = r.Str("category_slug")!,
        CoverPhoto = r.Str("cover_photo"),
    };
}
