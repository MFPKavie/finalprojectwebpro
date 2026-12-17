using System.Data.Common;
using PassItOn.Models;

namespace PassItOn.Data;

public class UserDao(Db db)
{
    private const string Columns = "id, name, email, password_hash, faculty, line_id, avatar, role, created_at";

    public Task<User?> FindByEmailAsync(string email) =>
        db.QueryOneAsync($"SELECT {Columns} FROM users WHERE email = @email", Map, ("@email", email));

    public Task<User?> FindByIdAsync(int id) =>
        db.QueryOneAsync($"SELECT {Columns} FROM users WHERE id = @id", Map, ("@id", id));

    public async Task<bool> EmailExistsAsync(string email) =>
        await db.ScalarAsync("SELECT COUNT(*) FROM users WHERE email = @email", ("@email", email)) > 0;

    public async Task<int> CreateAsync(string name, string email, string passwordHash, string? faculty)
    {
        await using var con = await db.OpenAsync();
        await using var cmd = Db.Command(con,
            "INSERT INTO users (name, email, password_hash, faculty, role) VALUES (@name, @email, @hash, @faculty, 'student')",
            ("@name", name), ("@email", email), ("@hash", passwordHash), ("@faculty", faculty));
        await cmd.ExecuteNonQueryAsync();
        return (int)cmd.LastInsertedId;
    }

    public Task<int> UpdateProfileAsync(int id, string name, string? faculty, string? lineId, string? avatar) =>
        db.ExecuteAsync("UPDATE users SET name = @name, faculty = @faculty, line_id = @line, avatar = @avatar WHERE id = @id",
            ("@name", name), ("@faculty", faculty), ("@line", lineId), ("@avatar", avatar), ("@id", id));

    public Task<List<User>> FindActiveSellersAsync(int min) =>
        db.QueryAsync("""
            SELECT u.id, u.name, u.faculty, COUNT(l.id) AS listing_count,
                   SUM(l.status = 'sold') AS sold_count
              FROM users u JOIN listings l ON l.seller_id = u.id
             GROUP BY u.id, u.name, u.faculty
            HAVING COUNT(l.id) >= @min
             ORDER BY listing_count DESC, u.name
            """,
            r => new User
            {
                Id = r.Int("id"),
                Name = r.Str("name")!,
                Faculty = r.Str("faculty"),
                ListingCount = r.Int("listing_count"),
                SoldCount = r.Int("sold_count"),
            },
            ("@min", min));

    private static User Map(DbDataReader r) => new()
    {
        Id = r.Int("id"),
        Name = r.Str("name")!,
        Email = r.Str("email")!,
        PasswordHash = r.Str("password_hash")!,
        Faculty = r.Str("faculty"),
        LineId = r.Str("line_id"),
        Avatar = r.Str("avatar"),
        Role = r.Str("role")!,
        CreatedAt = r.Date("created_at"),
    };
}
