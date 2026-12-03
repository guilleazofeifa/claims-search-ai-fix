using Microsoft.Data.Sqlite;

namespace Claims;

public class ClaimsRepository
{
    // The only sort options that can reach the SQL text. The values are fixed column names written here,
    // so user input is never concatenated into the query.
    private static readonly IReadOnlyDictionary<string, string> SortColumns =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["date"] = "submitted_at",
            ["amount"] = "amount",
            ["status"] = "status",
        };

    private const int PageSize = 20;

    private readonly SqliteConnection _db;

    public ClaimsRepository(SqliteConnection db) => _db = db;

    // Search the claims of one member. Called by the claims page of the member website and by the support tool.
    // The search text is a bound parameter. Its LIKE wildcards are escaped, so it is matched literally.
    public IReadOnlyList<Claim> Search(int memberId, string? text, string? sortBy = "date", string? sortDir = "desc", int page = 0)
    {
        if (page < 0) throw new ArgumentOutOfRangeException(nameof(page), "Page must be zero or greater.");

        var column = ResolveSortColumn(sortBy);
        var direction = ResolveDirection(sortDir);
        var pattern = "%" + EscapeLike(text ?? "") + "%";

        using var cmd = _db.CreateCommand();
        cmd.CommandText =
            "SELECT id, provider, description, amount, status, submitted_at FROM claims " +
            "WHERE member_id = @member AND (description LIKE @text ESCAPE '\\' OR provider LIKE @text ESCAPE '\\') " +
            $"ORDER BY {column} {direction}, id {direction} LIMIT {PageSize} OFFSET @offset";
        cmd.Parameters.AddWithValue("@member", memberId);
        cmd.Parameters.AddWithValue("@text", pattern);
        cmd.Parameters.AddWithValue("@offset", page * PageSize);

        var results = new List<Claim>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            results.Add(new Claim(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                                  reader.GetDouble(3), reader.GetString(4), reader.GetString(5)));
        return results;
    }

    private static string ResolveSortColumn(string? sortBy)
    {
        if (sortBy is null) return "submitted_at";
        if (SortColumns.TryGetValue(sortBy, out var column)) return column;
        throw new ArgumentException("Unsupported sort option. Use date, amount or status.", nameof(sortBy));
    }

    private static string ResolveDirection(string? sortDir) => sortDir?.ToLowerInvariant() switch
    {
        null or "desc" => "DESC",
        "asc" => "ASC",
        _ => throw new ArgumentException("Unsupported sort direction. Use asc or desc.", nameof(sortDir)),
    };

    // Escapes the LIKE wildcards and the escape character itself (the ESCAPE clause uses backslash).
    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
