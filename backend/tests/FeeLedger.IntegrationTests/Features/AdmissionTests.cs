using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Npgsql;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>FR-AD-01..09: admission with a fee snapshot, warnings and registration numbers.</summary>
public class AdmissionTests(ApiFactory factory) : ApiTestBase(factory)
{
    private sealed record BranchDto(Guid Id, string Name, string Code);

    private sealed record CourseDto(Guid Id, string Name, long Fee);

    private sealed record ProgramDto(Guid Id, string Name, List<CourseDto> Courses);

    private sealed record LineDto(Guid CourseId, string Name, long Fee, long Discount, long Payable);

    private sealed record StudentDto(
        Guid Id, string RegistrationNo, string Name, string Mobile, Guid ProgramId, string ProgramName,
        Guid AdmissionBranchId, string AdmissionBranchName, decimal DiscountPercent, long TotalFee,
        long TotalDiscount, long TotalPayable, long PaidAmount, long Due, DateTimeOffset AdmittedAt, List<LineDto> Courses);

    private sealed record WarningDto(string Code, string Message);

    private sealed record AdmissionDto(StudentDto Student, List<WarningDto> Warnings);

    private sealed record LedgerDto(StudentDto Student, List<JsonElement> Payments, List<JsonElement> Reversals);

    private sealed record VectorLine(long Fee, long Discount, long Payable);

    private sealed record VectorExpected(long TotalFee, long TotalDiscount, long TotalPayable, List<VectorLine> Lines);

    private sealed record Vector(string Name, List<long> Fees, string DiscountPercent, VectorExpected Expected);

    private sealed record VectorFile(List<Vector> Vectors);

    private async Task<BranchDto> BranchAsync(string name = "Mirpur", string code = "001") =>
        await (await Client.PostJsonAsync("/branches", new { name, code })).ShouldBeAsync<BranchDto>(HttpStatusCode.Created);

    private async Task<ProgramDto> ProgramAsync(string name = "HSC 2027", params long[] fees)
    {
        fees = fees.Length == 0 ? [6000, 5000, 7000] : fees;
        var courses = fees.Select((fee, i) => new { name = $"Course {i + 1}", fee }).ToArray();
        return await (await Client.PostJsonAsync("/programs", new { name, courses })).ShouldBeAsync<ProgramDto>(HttpStatusCode.Created);
    }

    private Task<HttpResponseMessage> AdmitAsync(object body) => Client.PostJsonAsync("/students", body);

    private static object Body(BranchDto branch, ProgramDto program, IEnumerable<Guid>? courseIds = null,
        decimal discountPercent = 15, string name = "Rahim Uddin", string mobile = "01712345678") => new
        {
            name,
            mobile,
            programId = program.Id,
            courseIds = (courseIds ?? program.Courses.Select(c => c.Id)).ToArray(),
            discountPercent,
            branchId = branch.Id,
        };

    private async Task<AdmissionDto> AdmitOkAsync(object body) =>
        await (await AdmitAsync(body)).ShouldBeAsync<AdmissionDto>(HttpStatusCode.Created);

    [Fact]
    public async Task Admission_returns_the_course_wise_breakdown()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();

        var response = await AdmitAsync(Body(branch, program, mobile: "+880 1712-345678"));

        var admission = await response.ShouldBeAsync<AdmissionDto>(HttpStatusCode.Created);
        var student = admission.Student;
        Assert.Empty(admission.Warnings);
        Assert.Equal($"/students/{student.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal("0012600001", student.RegistrationNo);
        Assert.Equal("01712345678", student.Mobile);
        Assert.Equal(("HSC 2027", "Mirpur"), (student.ProgramName, student.AdmissionBranchName));
        Assert.Equal((18000L, 2700L, 15300L, 0L, 15300L),
            (student.TotalFee, student.TotalDiscount, student.TotalPayable, student.PaidAmount, student.Due));
        Assert.Equal([900L, 750L, 1050L], student.Courses.Select(c => c.Discount));
        Assert.Equal(ApiFactory.DefaultNow, student.AdmittedAt);

        var ledger = await (await Client.GetAsync(response.Headers.Location)).ShouldBeAsync<LedgerDto>(HttpStatusCode.OK);
        var fetched = ledger.Student;
        Assert.Empty(ledger.Payments);
        Assert.Empty(ledger.Reversals);
        Assert.Equal(student with { Courses = null! }, fetched with { Courses = null! });
        Assert.Equal(student.Courses, fetched.Courses);
    }

    [Fact]
    public async Task A_later_fee_change_does_not_change_an_admitted_student()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();
        var student = (await AdmitOkAsync(Body(branch, program))).Student;

        var patch = await Client.PatchAsJsonAsync(new Uri($"/courses/{program.Courses[0].Id}", UriKind.Relative),
            new { fee = 9000 }, HttpAssertions.Json);
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var after = (await (await Client.GetAsync(new Uri($"/students/{student.Id}", UriKind.Relative)))
            .ShouldBeAsync<LedgerDto>(HttpStatusCode.OK)).Student;
        Assert.Equal(6000, after.Courses[0].Fee);
        Assert.Equal(student.TotalPayable, after.TotalPayable);

        // The next admission uses the new fee.
        var next = (await AdmitOkAsync(Body(branch, program, discountPercent: 0, mobile: "01812345678"))).Student;
        Assert.Equal(9000, next.Courses[0].Fee);
    }

    public static TheoryData<string> VectorNames()
    {
        var data = new TheoryData<string>();
        foreach (var vector in LoadVectors())
        {
            data.Add(vector.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(VectorNames))]
    public async Task Admission_through_the_api_matches_the_shared_fee_vectors(string name)
    {
        var vector = LoadVectors().Single(v => v.Name == name);
        var branch = await BranchAsync();
        var program = await ProgramAsync("Vector program", [.. vector.Fees]);
        var percent = decimal.Parse(vector.DiscountPercent, CultureInfo.InvariantCulture);

        var student = (await AdmitOkAsync(Body(branch, program, discountPercent: percent))).Student;

        Assert.Equal((vector.Expected.TotalFee, vector.Expected.TotalDiscount, vector.Expected.TotalPayable),
            (student.TotalFee, student.TotalDiscount, student.TotalPayable));
        Assert.Equal(vector.Expected.Lines, student.Courses.Select(c => new VectorLine(c.Fee, c.Discount, c.Payable)));
    }

    [Fact]
    public async Task Only_the_chosen_courses_are_charged_in_program_order()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();

        var student = (await AdmitOkAsync(Body(branch, program,
            [program.Courses[2].Id, program.Courses[0].Id], discountPercent: 0))).Student;

        Assert.Equal(["Course 1", "Course 3"], student.Courses.Select(c => c.Name));
        Assert.Equal(13000, student.TotalPayable);
    }

    [Fact]
    public async Task Shape_errors_return_400_with_field_errors()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();
        var physics = program.Courses[0].Id;

        var response = await AdmitAsync(new
        {
            name = "  ",
            mobile = "0171234567",
            programId = program.Id,
            courseIds = new[] { physics, physics },
            discountPercent = 12.345m,
            branchId = branch.Id,
        });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(["courseIds[1]", "discountPercent", "mobile", "name"], problem.Errors!.Keys.Order());
    }

    [Theory]
    [InlineData("""{"courseIds":[],"discountPercent":101}""", new[] { "branchId", "courseIds", "discountPercent", "mobile", "name", "programId" })]
    [InlineData("""{"name":"A","mobile":"01712345678","programId":"00000000-0000-0000-0000-000000000000","courseIds":["00000000-0000-0000-0000-000000000000"],"branchId":"00000000-0000-0000-0000-000000000000"}""",
        new[] { "branchId", "courseIds[0]", "discountPercent", "programId" })]
    public async Task Missing_and_empty_fields_are_named(string json, string[] fields)
    {
        var response = await Client.PostRawJsonAsync("/students", json);

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Equal(fields, problem.Errors!.Keys.Order());
    }

    [Fact]
    public async Task Unknown_branch_program_or_course_returns_404()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();

        var noBranch = await AdmitAsync(Body(branch with { Id = Guid.NewGuid() }, program));
        var noProgram = await AdmitAsync(Body(branch, program with { Id = Guid.NewGuid() }, program.Courses.Select(c => c.Id)));
        var noCourse = await AdmitAsync(Body(branch, program, [program.Courses[0].Id, Guid.NewGuid()]));

        await noBranch.ShouldBeProblemAsync(HttpStatusCode.NotFound, "BRANCH_NOT_FOUND");
        await noProgram.ShouldBeProblemAsync(HttpStatusCode.NotFound, "PROGRAM_NOT_FOUND");
        await noCourse.ShouldBeProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
    }

    [Fact]
    public async Task A_course_from_another_program_returns_422_on_that_field()
    {
        var branch = await BranchAsync();
        var hsc = await ProgramAsync("HSC 2027");
        var ssc = await ProgramAsync("SSC 2027");

        var response = await AdmitAsync(Body(branch, hsc, [hsc.Courses[0].Id, ssc.Courses[1].Id]));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "COURSE_NOT_IN_PROGRAM");
        Assert.Equal(["courseIds[1]"], problem.Errors!.Keys);
        Assert.Equal(0, await CountAsync("students"));
    }

    [Fact]
    public async Task A_mobile_already_in_the_program_is_a_warning_not_an_error()
    {
        var branch = await BranchAsync();
        var hsc = await ProgramAsync("HSC 2027");
        var ssc = await ProgramAsync("SSC 2027");
        await AdmitOkAsync(Body(branch, hsc, name: "Rahim"));

        var sibling = await AdmitOkAsync(Body(branch, hsc, name: "Karim", mobile: "8801712345678"));
        var otherProgram = await AdmitOkAsync(Body(branch, ssc, name: "Rahim"));

        var warning = Assert.Single(sibling.Warnings);
        Assert.Equal("DUPLICATE_MOBILE_IN_PROGRAM", warning.Code);
        Assert.Contains("Rahim (0012600001)", warning.Message, StringComparison.Ordinal);
        Assert.Empty(otherProgram.Warnings);
        Assert.Equal(3, await CountAsync("students"));
    }

    [Fact]
    public async Task Registration_serials_are_consecutive_per_branch_and_restart_each_dhaka_year()
    {
        var mirpur = await BranchAsync("Mirpur", "001");
        var uttara = await BranchAsync("Uttara", "007");
        var program = await ProgramAsync();

        var a = (await AdmitOkAsync(Body(mirpur, program))).Student.RegistrationNo;
        var b = (await AdmitOkAsync(Body(uttara, program))).Student.RegistrationNo;
        var c = (await AdmitOkAsync(Body(mirpur, program))).Student.RegistrationNo;

        // 31 Dec 2026 18:00 UTC is already 1 Jan 2027 in Dhaka.
        Factory.Clock.Set(new DateTimeOffset(2026, 12, 31, 18, 0, 0, TimeSpan.Zero));
        var d = (await AdmitOkAsync(Body(mirpur, program))).Student.RegistrationNo;

        Assert.Equal(["0012600001", "0072600001", "0012600002", "0012700001"], [a, b, c, d]);
    }

    [Fact]
    public async Task Simultaneous_admissions_get_distinct_gap_free_serials()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(i => AdmitAsync(Body(branch, program, name: $"Student {i}", mobile: $"0171234560{i}"))));

        var numbers = new List<string>();
        foreach (var response in responses)
        {
            numbers.Add((await response.ShouldBeAsync<AdmissionDto>(HttpStatusCode.Created)).Student.RegistrationNo);
        }

        Assert.Equal(Enumerable.Range(1, 10).Select(i => $"00126{i:D5}"), numbers.Order());
    }

    [Fact]
    public async Task A_full_registration_series_returns_422()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();
        await ExecuteAsync($"INSERT INTO branch_registration_counters (branch_id, year, last_serial) VALUES ('{branch.Id}', 2026, 99999)");

        var response = await AdmitAsync(Body(branch, program));

        await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "REGISTRATION_SERIES_EXHAUSTED");
        Assert.Equal(0, await CountAsync("students"));
    }

    [Fact]
    public async Task A_failed_admission_does_not_use_up_a_serial()
    {
        var branch = await BranchAsync();
        var program = await ProgramAsync();
        await ExecuteAsync("ALTER TABLE students ADD CONSTRAINT ck_test_reject_once CHECK (name <> 'Reject Me')");

        try
        {
            var failed = await AdmitAsync(Body(branch, program, name: "Reject Me"));
            var ok = (await AdmitOkAsync(Body(branch, program))).Student;

            Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.StatusCode);
            Assert.Equal("0012600001", ok.RegistrationNo);
        }
        finally
        {
            await ExecuteAsync("ALTER TABLE students DROP CONSTRAINT ck_test_reject_once");
        }
    }

    [Fact]
    public async Task Unknown_student_returns_404()
    {
        var response = await Client.GetAsync(new Uri($"/students/{Guid.NewGuid()}", UriKind.Relative));

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "STUDENT_NOT_FOUND");
    }

    private static List<Vector> LoadVectors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fee-calculation.vectors.json");
        return JsonSerializer.Deserialize<VectorFile>(File.ReadAllText(path), JsonSerializerOptions.Web)!.Vectors;
    }

    private async Task<long> CountAsync(string table)
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table}", connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
