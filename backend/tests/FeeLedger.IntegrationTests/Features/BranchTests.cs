using System.Net;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Npgsql;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-BR-01..04: create and list branches.</summary>
public class BranchTests(ApiFactory factory) : ApiTestBase(factory)
{
    private sealed record BranchDto(Guid Id, string Name, string Code, DateTimeOffset CreatedAt);

    private Task<HttpResponseMessage> CreateAsync(string? name, string? code) =>
        Client.PostJsonAsync("/branches", new { name, code });

    private async Task<List<BranchDto>> ListAsync() =>
        await (await Client.GetAsync(new Uri("/branches", UriKind.Relative))).ShouldBeAsync<List<BranchDto>>(HttpStatusCode.OK);

    [Fact]
    public async Task Create_returns_201_with_location_and_zero_padded_code()
    {
        var response = await CreateAsync("Mirpur", "001");

        var branch = await response.ShouldBeAsync<BranchDto>(HttpStatusCode.Created);
        Assert.Equal("Mirpur", branch.Name);
        Assert.Equal("001", branch.Code);
        Assert.Equal(ApiFactory.DefaultNow, branch.CreatedAt);
        Assert.Equal($"/branches/{branch.Id}", response.Headers.Location?.OriginalString);

        var fetched = await (await Client.GetAsync(response.Headers.Location)).ShouldBeAsync<BranchDto>(HttpStatusCode.OK);
        Assert.Equal(branch, fetched);
    }

    [Fact]
    public async Task List_is_ordered_by_code()
    {
        await CreateAsync("Uttara", "020");
        await CreateAsync("Mirpur", "001");
        await CreateAsync("Dhanmondi", "005");

        var branches = await ListAsync();

        Assert.Equal(["001", "005", "020"], branches.Select(b => b.Code));
    }

    [Fact]
    public async Task Name_is_trimmed_and_inner_spaces_collapsed()
    {
        var branch = await (await CreateAsync("  Mirpur   DOHS ", "001")).ShouldBeAsync<BranchDto>(HttpStatusCode.Created);

        Assert.Equal("Mirpur DOHS", branch.Name);
    }

    [Theory]
    [InlineData("MIRPUR")]
    [InlineData(" mirpur  ")]
    public async Task Duplicate_name_ignoring_case_and_spaces_is_409_on_the_name_field(string duplicate)
    {
        await CreateAsync("Mirpur", "001");

        var problem = await (await CreateAsync(duplicate, "002")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "BRANCH_NAME_TAKEN");

        Assert.True(problem.Errors!.ContainsKey("name"));
    }

    [Fact]
    public async Task Duplicate_code_is_409_on_the_code_field()
    {
        await CreateAsync("Mirpur", "001");

        var problem = await (await CreateAsync("Uttara", "001")).ShouldBeProblemAsync(HttpStatusCode.Conflict, "BRANCH_CODE_TAKEN");

        Assert.Contains("001", problem.Errors!["code"].Single(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0a1")]
    [InlineData("000")]
    [InlineData("1")]
    [InlineData("0001")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Invalid_code_is_a_field_error(string? code)
    {
        var problem = await (await CreateAsync("Mirpur", code)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.True(problem.Errors!.ContainsKey("code"));
    }

    [Fact]
    public async Task Numeric_code_is_a_field_error_not_a_crash()
    {
        var response = await Client.PostRawJsonAsync("/branches", """{ "name": "Mirpur", "code": 1 }""");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.Errors!.ContainsKey("code"));
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Blank_name_is_a_field_error(string? name)
    {
        var problem = await (await CreateAsync(name, "001")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.True(problem.Errors!.ContainsKey("name"));
    }

    [Fact]
    public async Task Too_long_name_is_a_field_error()
    {
        var problem = await (await CreateAsync(new string('x', 101), "001")).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.True(problem.Errors!.ContainsKey("name"));
    }

    [Fact]
    public async Task Receipt_counter_row_is_created_with_the_branch()
    {
        var branch = await (await CreateAsync("Mirpur", "001")).ShouldBeAsync<BranchDto>(HttpStatusCode.Created);

        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT last_serial FROM branch_receipt_counters WHERE branch_id = @id", connection);
        command.Parameters.AddWithValue("id", branch.Id);

        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task New_branch_is_listed_immediately_even_after_the_list_was_cached()
    {
        await CreateAsync("Mirpur", "001");
        Assert.Single(await ListAsync()); // populates branches:all in Redis

        await CreateAsync("Uttara", "002");

        Assert.Equal(2, (await ListAsync()).Count);
    }

    [Fact]
    public async Task List_is_served_from_the_cache()
    {
        await CreateAsync("Mirpur", "001");
        await ListAsync();

        // Change the row behind the API's back: a cached list keeps the old name.
        await using (var connection = new NpgsqlConnection(Factory.PostgresConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("UPDATE branches SET name = 'Renamed'", connection);
            await command.ExecuteNonQueryAsync();
        }

        Assert.Equal("Mirpur", (await ListAsync()).Single().Name);
    }

    [Fact]
    public async Task Racing_duplicates_give_one_201_and_one_clean_409()
    {
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(i => CreateAsync("Mirpur", $"00{i + 1}")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var conflict in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await conflict.ShouldBeProblemAsync(HttpStatusCode.Conflict, "BRANCH_NAME_TAKEN");
        }
    }

    [Fact]
    public async Task Unknown_branch_is_404()
    {
        var response = await Client.GetAsync(new Uri($"/branches/{Guid.NewGuid()}", UriKind.Relative));

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
    }
}
