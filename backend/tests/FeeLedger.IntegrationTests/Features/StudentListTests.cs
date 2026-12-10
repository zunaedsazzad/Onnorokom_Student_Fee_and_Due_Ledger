using System.Net;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Npgsql;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-SL-01..05: search, filters, sorting and paging of the student list.</summary>
public class StudentListTests(ApiFactory factory) : ApiTestBase(factory)
{
    private sealed record BranchDto(Guid Id);

    private sealed record ProgramDto(Guid Id, List<CourseDto> Courses);

    private sealed record CourseDto(Guid Id);

    private sealed record StudentDto(Guid Id);

    private sealed record AdmissionDto(StudentDto Student);

    private sealed record ItemDto(
        Guid Id, string RegistrationNo, string Name, string Mobile, Guid ProgramId, string ProgramName,
        Guid AdmissionBranchId, string AdmissionBranchName, long TotalPayable, long PaidAmount, long Due,
        DateTimeOffset AdmittedAt);

    private sealed record PageDto(List<ItemDto> Items, int Page, int Size, long TotalItems, int TotalPages);

    private Guid _mirpur;
    private Guid _uttara;
    private ProgramDto _hsc = null!;
    private ProgramDto _ssc = null!;

    private async Task SeedAsync()
    {
        _mirpur = (await (await Client.PostJsonAsync("/branches", new { name = "Mirpur", code = "001" }))
            .ShouldBeAsync<BranchDto>(HttpStatusCode.Created)).Id;
        _uttara = (await (await Client.PostJsonAsync("/branches", new { name = "Uttara", code = "002" }))
            .ShouldBeAsync<BranchDto>(HttpStatusCode.Created)).Id;
        _hsc = await ProgramAsync("HSC 2027", 10000);
        _ssc = await ProgramAsync("SSC 2027", 4000);
    }

    private async Task<ProgramDto> ProgramAsync(string name, long fee) =>
        await (await Client.PostJsonAsync("/programs", new { name, courses = new[] { new { name = "Physics", fee } } }))
            .ShouldBeAsync<ProgramDto>(HttpStatusCode.Created);

    private async Task<Guid> AdmitAsync(string name, string mobile, Guid branchId, ProgramDto program, decimal discount = 0)
    {
        var body = new
        {
            name,
            mobile,
            programId = program.Id,
            courseIds = new[] { program.Courses[0].Id },
            discountPercent = discount,
            branchId,
        };
        return (await (await Client.PostJsonAsync("/students", body)).ShouldBeAsync<AdmissionDto>(HttpStatusCode.Created)).Student.Id;
    }

    private async Task<PageDto> ListAsync(string query = "") =>
        await (await Client.GetAsync(new Uri($"/students{query}", UriKind.Relative))).ShouldBeAsync<PageDto>(HttpStatusCode.OK);

    private static List<string> Names(PageDto page) => page.Items.Select(i => i.Name).ToList();

    private async Task MarkPaidAsync(Guid studentId, long amount)
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE students SET paid_amount = @amount WHERE id = @id", connection);
        command.Parameters.AddWithValue("amount", amount);
        command.Parameters.AddWithValue("id", studentId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Rahim (Mirpur, HSC), Karim (Uttara, HSC, 50% off), Salma (Mirpur, SSC), one day apart.</summary>
    private async Task<(Guid Rahim, Guid Karim, Guid Salma)> SeedThreeAsync()
    {
        await SeedAsync();
        var rahim = await AdmitAsync("Rahim Uddin", "01712345678", _mirpur, _hsc);
        Factory.Clock.Advance(TimeSpan.FromDays(1));
        var karim = await AdmitAsync("Karim Hasan", "01812345678", _uttara, _hsc, discount: 50);
        Factory.Clock.Advance(TimeSpan.FromDays(1));
        var salma = await AdmitAsync("salma akter", "01912000111", _mirpur, _ssc);
        return (rahim, karim, salma);
    }

    [Fact]
    public async Task Lists_every_student_with_program_payable_paid_and_due()
    {
        var (rahim, _, _) = await SeedThreeAsync();
        await MarkPaidAsync(rahim, 4000);

        var page = await ListAsync();

        Assert.Equal((1, 20, 3L, 1), (page.Page, page.Size, page.TotalItems, page.TotalPages));
        var row = page.Items.Single(i => i.Id == rahim);
        Assert.Equal(("Rahim Uddin", "01712345678", "HSC 2027", "Mirpur"),
            (row.Name, row.Mobile, row.ProgramName, row.AdmissionBranchName));
        Assert.Equal((10000L, 4000L, 6000L), (row.TotalPayable, row.PaidAmount, row.Due));
        Assert.Equal("0012600001", row.RegistrationNo);
    }

    [Theory]
    [InlineData("?q=rahim", new[] { "Rahim Uddin" })]
    [InlineData("?q=UDD", new[] { "Rahim Uddin" })]
    [InlineData("?q=%20%20salma%20%20AKTER%20", new[] { "salma akter" })]
    [InlineData("?q=a", new[] { "Karim Hasan", "Rahim Uddin", "salma akter" })]
    [InlineData("?q=nobody", new string[0])]
    public async Task Name_search_is_partial_and_case_insensitive(string query, string[] expected)
    {
        await SeedThreeAsync();

        Assert.Equal(expected, Names(await ListAsync(query)));
    }

    [Theory]
    [InlineData("?q=345678", new[] { "Karim Hasan", "Rahim Uddin" })]
    [InlineData("?q=0171", new[] { "Rahim Uddin" })]
    [InlineData("?q=%2B880171", new[] { "Rahim Uddin" })]
    [InlineData("?q=0191-200", new[] { "salma akter" })]
    public async Task Digit_search_is_a_partial_mobile_match(string query, string[] expected)
    {
        await SeedThreeAsync();

        Assert.Equal(expected, Names(await ListAsync(query)));
    }

    [Fact]
    public async Task Like_wildcards_in_the_search_are_literal()
    {
        await SeedAsync();
        await AdmitAsync("Rahim Uddin", "01712345678", _mirpur, _hsc);
        await AdmitAsync("100% Rahim", "01712345679", _mirpur, _hsc);
        await AdmitAsync("Under_score", "01712345670", _mirpur, _hsc);

        Assert.Equal(["100% Rahim"], Names(await ListAsync("?q=%25%20r")));
        Assert.Equal(["Under_score"], Names(await ListAsync("?q=r_s")));
        Assert.Empty(Names(await ListAsync("?q=%5C")));
    }

    [Fact]
    public async Task Filters_by_branch_program_and_due()
    {
        var (rahim, karim, _) = await SeedThreeAsync();
        await MarkPaidAsync(rahim, 10000);
        await MarkPaidAsync(karim, 1000);

        Assert.Equal(["Rahim Uddin", "salma akter"], Names(await ListAsync($"?branchId={_mirpur}")));
        Assert.Equal(["Karim Hasan", "Rahim Uddin"], Names(await ListAsync($"?programId={_hsc.Id}")));
        Assert.Equal(["Karim Hasan", "salma akter"], Names(await ListAsync("?hasDue=true")));
        Assert.Equal(["Rahim Uddin"], Names(await ListAsync("?hasDue=false")));
        Assert.Equal(["salma akter"], Names(await ListAsync($"?branchId={_mirpur}&hasDue=true&q=a")));
    }

    [Theory]
    [InlineData("", new[] { "Karim Hasan", "Rahim Uddin", "salma akter" })]
    [InlineData("?sort=-name", new[] { "salma akter", "Rahim Uddin", "Karim Hasan" })]
    [InlineData("?sort=due", new[] { "salma akter", "Karim Hasan", "Rahim Uddin" })]
    [InlineData("?sort=-due", new[] { "Rahim Uddin", "Karim Hasan", "salma akter" })]
    [InlineData("?sort=admittedAt", new[] { "Rahim Uddin", "Karim Hasan", "salma akter" })]
    [InlineData("?sort=-admittedAt", new[] { "salma akter", "Karim Hasan", "Rahim Uddin" })]
    public async Task Sorts_by_name_due_or_admission_date(string query, string[] expected)
    {
        // Dues: Rahim 10000, Karim 5000, Salma 4000.
        await SeedThreeAsync();

        Assert.Equal(expected, Names(await ListAsync(query)));
    }

    [Fact]
    public async Task Pages_are_stable_and_out_of_range_values_are_clamped()
    {
        await SeedAsync();
        for (var i = 0; i < 5; i++)
        {
            await AdmitAsync("Same Name", $"0171234567{i}", _mirpur, _hsc);
        }

        var first = await ListAsync("?size=2&page=1");
        var second = await ListAsync("?size=2&page=2");
        var third = await ListAsync("?size=2&page=3");
        var beyond = await ListAsync("?size=2&page=9");
        var clamped = await ListAsync("?size=1000&page=0");

        Assert.Equal((5L, 3), (first.TotalItems, first.TotalPages));
        var ids = first.Items.Concat(second.Items).Concat(third.Items).Select(i => i.Id).ToList();
        Assert.Equal(5, ids.Distinct().Count());
        Assert.Empty(beyond.Items);
        Assert.Equal((1, 100, 5), (clamped.Page, clamped.Size, clamped.Items.Count));
    }

    [Fact]
    public async Task An_unknown_sort_or_a_bad_filter_is_a_400()
    {
        var sort = await Client.GetAsync(new Uri("/students?sort=mobile", UriKind.Relative));
        var branch = await Client.GetAsync(new Uri("/students?branchId=abc", UriKind.Relative));
        var longQuery = await Client.GetAsync(new Uri($"/students?q={new string('a', 101)}", UriKind.Relative));

        Assert.True((await sort.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED")).Errors!.ContainsKey("sort"));
        Assert.Equal(HttpStatusCode.BadRequest, branch.StatusCode);
        Assert.True((await longQuery.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED")).Errors!.ContainsKey("q"));
    }

    [Fact]
    public async Task An_empty_list_is_an_empty_page()
    {
        var page = await ListAsync();

        Assert.Equal((0L, 0), (page.TotalItems, page.TotalPages));
        Assert.Empty(page.Items);
    }
}
