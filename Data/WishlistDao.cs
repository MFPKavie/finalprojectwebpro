using MySqlConnector;

namespace PassItOn.Data;

public class WishlistDao(Db db)
{
    /// <summary>Saves the listing, or un-saves it if it was saved. Returns true when it is now saved.</summary>
    public async Task<bool> ToggleAsync(int userId, int listingId)
    {
        await using var con = await db.OpenAsync();
        await using (var del = Db.Command(con, "DELETE FROM wishlist WHERE user_id = @user AND listing_id = @listing",
                         ("@user", userId), ("@listing", listingId)))
        {
            if (await del.ExecuteNonQueryAsync() == 1) return false;
        }
        try
        {
            await using var ins = Db.Command(con, "INSERT INTO wishlist (user_id, listing_id) VALUES (@user, @listing)",
                ("@user", userId), ("@listing", listingId));
            await ins.ExecuteNonQueryAsync();
        }
        catch (MySqlException e) when (Db.IsDuplicate(e))
        {
            // a double-click already saved it
        }
        return true;
    }

    public async Task<int> CountAsync(int listingId) =>
        (int)await db.ScalarAsync("SELECT COUNT(*) FROM wishlist WHERE listing_id = @id", ("@id", listingId));

    public async Task<HashSet<int>> ListingIdsAsync(int userId) =>
        [.. await db.QueryAsync("SELECT listing_id FROM wishlist WHERE user_id = @id", r => r.Int("listing_id"), ("@id", userId))];
}
