using System.Data.Common;
using MySqlConnector;

namespace PassItOn.Data;

/// <summary>Opens connections and runs commands; one instance for the whole application (Lecture 15).</summary>
public sealed class Db
{
    private readonly string? _connectionString;

    public Db(string connectionString, string? password)
    {
        if (password == null) return; // reported on first use, so the error page explains it
        // the builder writes the string for us: no password typed into source or settings (Lecture 15)
        _connectionString = new MySqlConnectionStringBuilder(connectionString) { Password = password }.ConnectionString;
    }

    // MySQL error numbers (Lecture 5): 1062 duplicate key, 1451 delete blocked by a foreign key
    public static bool IsDuplicate(MySqlException e) => e.Number == 1062;
    public static bool IsStillReferenced(MySqlException e) => e.Number == 1451;

    public async Task<MySqlConnection> OpenAsync()
    {
        if (_connectionString == null)
        {
            throw new InvalidOperationException("The PIO_DB_PASSWORD environment variable is not set");
        }
        var con = new MySqlConnection(_connectionString);
        await con.OpenAsync();
        return con;
    }

    /// <summary>One helper for every command: each value becomes a parameter, and null becomes DBNull.Value.</summary>
    public static MySqlCommand Command(MySqlConnection con, string sql, params (string Name, object? Value)[] args) =>
        Command(con, null, sql, args);

    /// <summary>The same, for a command that is part of a transaction.</summary>
    public static MySqlCommand Command(MySqlConnection con, MySqlTransaction? tx, string sql,
                                       params (string Name, object? Value)[] args)
    {
        var cmd = new MySqlCommand(sql, con, tx);
        foreach (var (name, value) in args)
        {
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
        return cmd;
    }

    public async Task<List<T>> QueryAsync<T>(string sql, Func<DbDataReader, T> map, params (string, object?)[] args)
    {
        await using var con = await OpenAsync();
        await using var cmd = Command(con, sql, args);
        await using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<T>();
        while (await reader.ReadAsync())
        {
            list.Add(map(reader));
        }
        return list;
    }

    public async Task<T?> QueryOneAsync<T>(string sql, Func<DbDataReader, T> map, params (string, object?)[] args)
        where T : class
    {
        var list = await QueryAsync(sql, map, args);
        return list.Count == 0 ? null : list[0];
    }

    public async Task<long> ScalarAsync(string sql, params (string, object?)[] args)
    {
        await using var con = await OpenAsync();
        await using var cmd = Command(con, sql, args);
        object? value = await cmd.ExecuteScalarAsync();
        return value == null || value is DBNull ? 0 : Convert.ToInt64(value);
    }

    /// <summary>INSERT, UPDATE or DELETE; returns the number of rows changed.</summary>
    public async Task<int> ExecuteAsync(string sql, params (string, object?)[] args)
    {
        await using var con = await OpenAsync();
        await using var cmd = Command(con, sql, args);
        return await cmd.ExecuteNonQueryAsync();
    }
}

public static class ReaderExtensions
{
    public static string? Str(this DbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? null : r.GetString(i);
    }

    public static int Int(this DbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i));
    }

    public static DateTime Date(this DbDataReader r, string column) => r.GetDateTime(r.GetOrdinal(column));
}
