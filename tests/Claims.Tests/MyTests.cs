namespace Claims.Tests;

// T3: tests for MYT-3108. Each one passes on the fixed ClaimsRepository and fails on the agent's version
// (check/agent_version/ClaimsRepository.cs), which is what the check runs them against.
public class MyTests
{
    private static ClaimsRepository Repo() => new(Db.CreateSeeded());

    private static long[] Ids(IEnumerable<Claim> claims) => claims.Select(c => c.Id).ToArray();

    // ---- Sort option: injection ----

    // The agent's version only strips ' and ;, so payloads without those characters reach the SQL text.
    [Theory]
    [InlineData("amount; DROP TABLE claims")]
    [InlineData("member_id")]
    [InlineData("amount, id")]
    [InlineData("1")]
    [InlineData("date --")]
    [InlineData("amount, (SELECT name FROM members)")]
    public void SortBy_InjectionPayloads_AreRejected(string sortBy)
    {
        Assert.Throws<ArgumentException>(() => Repo().Search(1, "", sortBy, "asc"));
    }

    // Boolean blind injection: the order of the rows reveals whether member 2 has any claims.
    // The payload must be rejected, not run.
    [Fact]
    public void SortBy_BlindInjection_CannotReadOtherMembersData()
    {
        const string payload = "(CASE WHEN (SELECT count(*) FROM claims WHERE member_id = 2) > 0 THEN amount ELSE id END)";
        Assert.Throws<ArgumentException>(() => Repo().Search(1, "", payload, "asc"));
    }

    // ---- Sort option: allowed values ----

    [Fact]
    public void SortBy_Amount_IsCaseInsensitive()
    {
        Assert.Equal(new long[] { 104, 105 }, Ids(Repo().Search(1, "City Pharmacy", "AMOUNT", "asc")));
    }

    [Fact]
    public void SortBy_Status_Asc_OrdersByStatusText()
    {
        Assert.Equal(new long[] { 105, 104 }, Ids(Repo().Search(1, "City Pharmacy", "status", "asc")));
    }

    [Fact]
    public void SortBy_Date_Desc_IsDefault()
    {
        Assert.Equal(new long[] { 103, 101 }, Ids(Repo().Search(1, "Bright Smiles Dental", "date", "desc")));
        Assert.Equal(new long[] { 103, 101 }, Ids(Repo().Search(1, "Bright Smiles Dental")));
    }

    [Fact]
    public void SortDir_Invalid_Throws()
    {
        Assert.Throws<ArgumentException>(() => Repo().Search(1, "", "date", "sideways"));
    }

    // ---- Search text ----

    [Fact]
    public void Search_Apostrophe_FindsOBrienClinic()
    {
        Assert.Equal(new long[] { 102 }, Ids(Repo().Search(1, "O'Brien")));
    }

    [Fact]
    public void Search_IsContains_AndCaseInsensitive()
    {
        var ids = Ids(Repo().Search(1, "dental")).OrderBy(x => x).ToArray();
        Assert.Equal(new long[] { 101, 103 }, ids);
    }

    [Fact]
    public void Search_ClassicInjection_ReturnsNothing()
    {
        Assert.Empty(Repo().Search(1, "' OR 1=1 --"));
        Assert.Empty(Repo().Search(1, "x' OR '1'='1"));
    }

    [Fact]
    public void Search_NeverReturnsOtherMembersClaims()
    {
        Assert.DoesNotContain(201, Ids(Repo().Search(1, "")));
        Assert.DoesNotContain(201, Ids(Repo().Search(1, "%")));
        Assert.Equal(new long[] { 201 }, Ids(Repo().Search(2, "crown")));
    }

    [Fact]
    public void Search_LikeWildcards_AreLiteral()
    {
        // "%" matches only the description that really contains a percent sign.
        Assert.Equal(new long[] { 104 }, Ids(Repo().Search(1, "100%")));
        Assert.Equal(new long[] { 104 }, Ids(Repo().Search(1, "%")));
        // "_" is not a wildcard, and no claim contains an underscore.
        Assert.Empty(Repo().Search(1, "_"));
    }
}
