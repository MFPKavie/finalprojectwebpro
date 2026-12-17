using PassItOn.Models;

namespace PassItOn.Data;

public class PhotoDao(Db db)
{
    public Task<List<Photo>> FindByListingAsync(int listingId) =>
        db.QueryAsync("SELECT id, listing_id, file_name, sort_order FROM listing_photos WHERE listing_id = @id ORDER BY sort_order, id",
            r => new Photo(r.Int("id"), r.Int("listing_id"), r.Str("file_name")!, r.Int("sort_order")),
            ("@id", listingId));

    // the image bytes live in MySQL, not on disk: free hosts wipe their disk on every restart
    public Task<int> SaveFileAsync(string fileName, byte[] data) =>
        db.ExecuteAsync("INSERT INTO photo_files (file_name, data) VALUES (@name, @data)", ("@name", fileName), ("@data", data));

    public async Task<byte[]?> ReadFileAsync(string fileName)
    {
        var rows = await db.QueryAsync("SELECT data FROM photo_files WHERE file_name = @name",
            r => (byte[])r["data"], ("@name", fileName));
        return rows.Count == 0 ? null : rows[0];
    }

    public Task<int> DeleteFileAsync(string fileName) =>
        db.ExecuteAsync("DELETE FROM photo_files WHERE file_name = @name", ("@name", fileName));
}
