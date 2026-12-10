using System.Net;
using System.Net.Http.Json;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Npgsql;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-PG-01..05: programs with courses, fee changes and fee history.</summary>
public class ProgramTests(ApiFactory factory) : ApiTestBase(factory)
{
    private sealed record CourseDto(Guid Id, Guid ProgramId, string Name, long Fee, int Position, DateTimeOffset UpdatedAt);

    private sealed record ProgramDto(Guid Id, string Name, DateTimeOffset CreatedAt, List<CourseDto> Courses);

    private sealed record FeeChangeDto(Guid Id, long OldFee, long NewFee, DateTimeOffset ChangedAt);

    private static object Hsc(string name = "HSC 2027 Academic Batch") => new
    {
        name,
        courses = new object[]
        {
            new { name = "Physics", fee = 5000 },
            new { name = "Chemistry", fee = 4500 },
            new { name = "Math", fee = 0 },
        },
    };

    private Task<HttpResponseMessage> CreateAsync(object body) => Client.PostJsonAsync("/programs", body);

    private async Task<ProgramDto> CreateHscAsync() =>
        await (await CreateAsync(Hsc())).ShouldBeAsync<ProgramDto>(HttpStatusCode.Created);

    private async Task<List<ProgramDto>> ListAsync() =>
        await (await Client.GetAsync(new Uri("/programs", UriKind.Relative))).ShouldBeAsync<List<ProgramDto>>(HttpStatusCode.OK);

    private Task<HttpResponseMessage> PatchFeeAsync(Guid courseId, object fee) =>
        Client.PatchAsJsonAsync(new Uri($"/courses/{courseId}", UriKind.Relative), new { fee }, HttpAssertions.Json);

    private async Task<List<FeeChangeDto>> HistoryAsync(Guid courseId) =>
        await (await Client.GetAsync(new Uri($"/courses/{courseId}/fee-history", UriKind.Relative)))
            .ShouldBeAsync<List<FeeChangeDto>>(HttpStatusCode.OK);

    private async Task<long> CountAsync(string table)
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table}", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Create_returns_the_program_with_courses_in_entry_order()
    {
        var response = await CreateAsync(new
        {
            name = "  HSC 2027   Academic Batch ",
            courses = new object[] { new { name = " Physics ", fee = 5000 }, new { name = "Chemistry", fee = 4500 } },
        });

        var program = await response.ShouldBeAsync<ProgramDto>(HttpStatusCode.Created);
        Assert.Equal("HSC 2027 Academic Batch", program.Name);
        Assert.Equal(["Physics", "Chemistry"], program.Courses.Select(c => c.Name));
        Assert.Equal([5000L, 4500L], program.Courses.Select(c => c.Fee));
        Assert.Equal([0, 1], program.Courses.Select(c => c.Position));
        Assert.All(program.Courses, c => Assert.Equal(program.Id, c.ProgramId));
        Assert.Equal($"/programs/{program.Id}", response.Headers.Location?.OriginalString);

        var fetched = await (await Client.GetAsync(response.Headers.Location)).ShouldBeAsync<ProgramDto>(HttpStatusCode.OK);
        Assert.Equal(program.Courses, fetched.Courses);
    }

    [Fact]
    public async Task List_returns_programs_by_name_with_their_courses()
    {
        await CreateAsync(Hsc("SSC 2027"));
        await CreateAsync(Hsc("HSC 2027"));

        var programs = await ListAsync();

        Assert.Equal(["HSC 2027", "SSC 2027"], programs.Select(p => p.Name));
        Assert.All(programs, p => Assert.Equal(["Physics", "Chemistry", "Math"], p.Courses.Select(c => c.Name)));
    }

    [Fact]
    public async Task One_invalid_course_creates_nothing()
    {
        var response = await CreateAsync(new
        {
            name = "HSC 2027",
            courses = new object[] { new { name = "Physics", fee = 5000 }, new { name = "Chemistry", fee = 1500.50m } },
        });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Contains("whole number of taka", problem.Errors!["courses[1].fee"].Single(), StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync("programs"));
        Assert.Equal(0, await CountAsync("courses"));
        Assert.Empty(await ListAsync());
    }

    [Fact]
    public async Task Duplicate_course_names_in_one_request_are_400_on_the_second_one()
    {
        var response = await CreateAsync(new
        {
            name = "HSC 2027",
            courses = new object[] { new { name = "Physics", fee = 5000 }, new { name = " PHYSICS ", fee = 1 } },
        });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.Errors!.ContainsKey("courses[1].name"));
        Assert.False(problem.Errors.ContainsKey("courses[0].name"));
    }

    [Fact]
    public async Task Same_course_name_in_different_programs_is_fine()
    {
        await (await CreateAsync(Hsc("HSC 2027"))).ShouldBeAsync<ProgramDto>(HttpStatusCode.Created);
        await (await CreateAsync(Hsc("SSC 2027"))).ShouldBeAsync<ProgramDto>(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Duplicate_program_name_ignoring_case_is_409_on_the_name_field()
    {
        await CreateHscAsync();

        var problem = await (await CreateAsync(Hsc("hsc 2027 academic batch")))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "PROGRAM_NAME_TAKEN");

        Assert.True(problem.Errors!.ContainsKey("name"));
    }

    [Fact]
    public async Task Racing_duplicate_programs_give_one_201_and_clean_409s()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CreateAsync(Hsc())));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var conflict in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await conflict.ShouldBeProblemAsync(HttpStatusCode.Conflict, "PROGRAM_NAME_TAKEN");
        }

        Assert.Equal(3, await CountAsync("courses"));
    }

    [Fact]
    public async Task A_program_needs_at_least_one_course()
    {
        var empty = await CreateAsync(new { name = "HSC 2027", courses = Array.Empty<object>() });
        var missing = await CreateAsync(new { name = "HSC 2027" });

        Assert.True((await empty.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED")).Errors!.ContainsKey("courses"));
        Assert.True((await missing.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED")).Errors!.ContainsKey("courses"));
    }

    [Fact]
    public async Task At_most_50_courses()
    {
        var courses = Enumerable.Range(1, 51).Select(i => new { name = $"Course {i}", fee = 100 }).ToArray();

        var problem = await (await CreateAsync(new { name = "Big", courses })).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.True(problem.Errors!.ContainsKey("courses"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10_000_001)]
    public async Task Fee_out_of_range_is_a_field_error(long fee)
    {
        var response = await CreateAsync(new { name = "HSC", courses = new object[] { new { name = "Physics", fee } } });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Contains("between 0 and 10,000,000", problem.Errors!["courses[0].fee"].Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_course_name_and_fee_are_field_errors()
    {
        var response = await CreateAsync(new { name = "HSC", courses = new object[] { new { name = " " } } });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.True(problem.Errors!.ContainsKey("courses[0].name"));
        Assert.True(problem.Errors.ContainsKey("courses[0].fee"));
    }

    [Fact]
    public async Task Fee_change_updates_the_course_and_records_history()
    {
        var physics = (await CreateHscAsync()).Courses[0];
        var changedAt = ApiFactory.DefaultNow.AddHours(2);
        Factory.Clock.Set(changedAt);

        var course = await (await PatchFeeAsync(physics.Id, 5500)).ShouldBeAsync<CourseDto>(HttpStatusCode.OK);

        Assert.Equal(5500, course.Fee);
        Assert.Equal(changedAt, course.UpdatedAt);
        var history = Assert.Single(await HistoryAsync(physics.Id));
        Assert.Equal((5000L, 5500L, changedAt), (history.OldFee, history.NewFee, history.ChangedAt));
    }

    [Fact]
    public async Task Same_fee_is_a_no_op_without_history()
    {
        var physics = (await CreateHscAsync()).Courses[0];

        var course = await (await PatchFeeAsync(physics.Id, 5000)).ShouldBeAsync<CourseDto>(HttpStatusCode.OK);

        Assert.Equal(physics, course);
        Assert.Empty(await HistoryAsync(physics.Id));
        Assert.Equal(0, await CountAsync("course_fee_changes"));
    }

    [Fact]
    public async Task History_is_newest_first()
    {
        var physics = (await CreateHscAsync()).Courses[0];
        await PatchFeeAsync(physics.Id, 5500);
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await PatchFeeAsync(physics.Id, 6000);

        var history = await HistoryAsync(physics.Id);

        Assert.Equal([(5500L, 6000L), (5000L, 5500L)], history.Select(h => (h.OldFee, h.NewFee)));
    }

    [Fact]
    public async Task Fee_change_is_visible_in_the_cached_program_list_at_once()
    {
        var physics = (await CreateHscAsync()).Courses[0];
        Assert.Equal(5000, (await ListAsync()).Single().Courses[0].Fee); // cached now

        await PatchFeeAsync(physics.Id, 5500);

        Assert.Equal(5500, (await ListAsync()).Single().Courses[0].Fee);
    }

    [Fact]
    public async Task New_program_is_listed_at_once_after_the_list_was_cached()
    {
        await CreateAsync(Hsc("HSC 2027"));
        Assert.Single(await ListAsync());

        await CreateAsync(Hsc("SSC 2027"));

        Assert.Equal(2, (await ListAsync()).Count);
    }

    [Theory]
    [InlineData(1500.5)]
    [InlineData(-10)]
    public async Task Invalid_new_fee_is_a_field_error(double fee)
    {
        var physics = (await CreateHscAsync()).Courses[0];

        var problem = await (await PatchFeeAsync(physics.Id, (decimal)fee)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.True(problem.Errors!.ContainsKey("fee"));
    }

    [Fact]
    public async Task Missing_fee_is_a_field_error()
    {
        var physics = (await CreateHscAsync()).Courses[0];

        var response = await Client.PatchAsJsonAsync(new Uri($"/courses/{physics.Id}", UriKind.Relative), new { });

        Assert.True((await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED")).Errors!.ContainsKey("fee"));
    }

    [Fact]
    public async Task Unknown_course_is_404()
    {
        await (await PatchFeeAsync(Guid.NewGuid(), 100)).ShouldProblem404Async();
        await (await Client.GetAsync(new Uri($"/courses/{Guid.NewGuid()}/fee-history", UriKind.Relative))).ShouldProblem404Async();
        await (await Client.GetAsync(new Uri($"/programs/{Guid.NewGuid()}", UriKind.Relative)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "PROGRAM_NOT_FOUND");
    }

    [Fact]
    public async Task Simultaneous_fee_changes_never_record_a_stale_old_fee()
    {
        var physics = (await CreateHscAsync()).Courses[0];

        var responses = await Task.WhenAll(Enumerable.Range(1, 6).Select(i => PatchFeeAsync(physics.Id, 5000 + (i * 100))));

        var succeeded = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        Assert.InRange(succeeded, 1, 6);
        foreach (var lost in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await lost.ShouldBeProblemAsync(HttpStatusCode.Conflict, "CONCURRENT_UPDATE");
        }

        // Every recorded change starts from the fee the previous one ended on: 5000 → … → final.
        var history = await HistoryAsync(physics.Id);
        Assert.Equal(succeeded, history.Count);
        var finalFee = (await ListAsync()).Single().Courses[0].Fee;
        var byOldFee = history.ToDictionary(h => h.OldFee, h => h.NewFee);
        var fee = 5000L;
        for (var i = 0; i < history.Count; i++)
        {
            fee = byOldFee[fee];
        }

        Assert.Equal(finalFee, fee);
    }
}

internal static class CourseAssertions
{
    public static Task<ProblemResponse> ShouldProblem404Async(this HttpResponseMessage response) =>
        response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
}
