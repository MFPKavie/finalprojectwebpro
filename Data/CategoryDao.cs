using PassItOn.Models;

namespace PassItOn.Data;

public class CategoryDao(Db db)
{
    public Task<List<Category>> FindAllAsync() =>
        db.QueryAsync("SELECT id, name, slug FROM categories ORDER BY id",
            r => new Category { Id = r.Int("id"), Name = r.Str("name")!, Slug = r.Str("slug")! });

    public Task<List<Category>> FindAllWithCountsAsync() =>
        db.QueryAsync("""
            SELECT c.id, c.name, c.slug,
                   COUNT(l.id) AS listing_count,
                   COALESCE(SUM(l.status = 'available'), 0) AS available_count,
                   COALESCE(SUM(l.status = 'sold'), 0) AS sold_count
              FROM categories c
              LEFT JOIN listings l ON l.category_id = c.id
             GROUP BY c.id, c.name, c.slug
             ORDER BY listing_count DESC, c.name
            """,
            r => new Category
            {
                Id = r.Int("id"),
                Name = r.Str("name")!,
                Slug = r.Str("slug")!,
                ListingCount = r.Int("listing_count"),
                AvailableCount = r.Int("available_count"),
                SoldCount = r.Int("sold_count"),
            });

    public Task<int> CreateAsync(string name, string slug) =>
        db.ExecuteAsync("INSERT INTO categories (name, slug) VALUES (@name, @slug)", ("@name", name), ("@slug", slug));

    public Task<int> RenameAsync(int id, string name, string slug) =>
        db.ExecuteAsync("UPDATE categories SET name = @name, slug = @slug WHERE id = @id",
            ("@name", name), ("@slug", slug), ("@id", id));

    public Task<int> DeleteAsync(int id) =>
        db.ExecuteAsync("DELETE FROM categories WHERE id = @id", ("@id", id));

    public async Task<int> ListingCountAsync(int id) =>
        (int)await db.ScalarAsync("SELECT COUNT(*) FROM listings WHERE category_id = @id", ("@id", id));
}
