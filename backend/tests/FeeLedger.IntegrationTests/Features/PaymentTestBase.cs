using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FeeLedger.IntegrationTests.Fixtures;
using FeeLedger.IntegrationTests.Support;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FeeLedger.IntegrationTests.Features;

/// <summary>Shared setup for payment tests: branches, a program, students and raw database reads.</summary>
public abstract class PaymentTestBase(ApiFactory factory) : ApiTestBase(factory)
{
    /// <summary>18,000 at 15% off.</summary>
    protected const long Payable = 15300;

    protected sealed record BranchDto(Guid Id, string Name, string Code);

    protected sealed record CourseDto(Guid Id, string Name, long Fee);

    protected sealed record ProgramDto(Guid Id, string Name, List<CourseDto> Courses);

    protected sealed record StudentDto(Guid Id, string RegistrationNo, string Name, Guid AdmissionBranchId,
        long TotalPayable, long PaidAmount, long Due);

    protected sealed record AdmissionDto(StudentDto Student);

    protected sealed record PaymentDto(Guid Id, Guid StudentId, Guid BranchId, string BranchName, string ReceiptNo,
        long Amount, DateTimeOffset ReceivedAt, DateTimeOffset RecordedAt, long DueAfter);

    protected sealed record RecordPaymentDto(PaymentDto Payment, string ReceiptNo, long Due);

    protected sealed record LedgerPaymentDto(Guid Id, string ReceiptNo, long Amount, DateTimeOffset ReceivedAt,
        DateTimeOffset RecordedAt, Guid BranchId, string BranchName, string Status, long DueAfter);

    protected sealed record LedgerDto(StudentDto Student, List<LedgerPaymentDto> Payments, List<JsonElement> Reversals);

    protected async Task<BranchDto> BranchAsync(string name = "Mirpur", string code = "001") =>
        await (await Client.PostJsonAsync("/branches", new { name, code })).ShouldBeAsync<BranchDto>(HttpStatusCode.Created);

    protected async Task<ProgramDto> ProgramAsync(string name = "HSC 2027") =>
        await (await Client.PostJsonAsync("/programs", new
        {
            name,
            courses = new[] { new { name = "Physics", fee = 6000 }, new { name = "Chemistry", fee = 5000 }, new { name = "Math", fee = 7000 } },
        })).ShouldBeAsync<ProgramDto>(HttpStatusCode.Created);

    /// <summary>A student owing <see cref="Payable"/>, admitted at <paramref name="branch"/>.</summary>
    protected async Task<StudentDto> StudentAsync(BranchDto branch, ProgramDto program, string mobile = "01712345678") =>
        (await (await Client.PostJsonAsync("/students", new
        {
            name = "Rahim Uddin",
            mobile,
            programId = program.Id,
            courseIds = program.Courses.Select(c => c.Id).ToArray(),
            discountPercent = 15,
            branchId = branch.Id,
        })).ShouldBeAsync<AdmissionDto>(HttpStatusCode.Created)).Student;

    /// <summary>One branch, one program and one student owing <see cref="Payable"/>.</summary>
    protected async Task<(BranchDto Branch, StudentDto Student)> ScenarioAsync()
    {
        var branch = await BranchAsync();
        var student = await StudentAsync(branch, await ProgramAsync());
        return (branch, student);
    }

    protected static object Body(BranchDto branch, long amount, DateTimeOffset? receivedAt = null) =>
        new { amount, receivedAt, branchId = branch.Id };

    /// <summary>POSTs a payment with a new key unless one is given.</summary>
    protected Task<HttpResponseMessage> PayAsync(Guid studentId, object body, string? key = null, HttpClient? client = null) =>
        (client ?? Client).PostJsonAsync($"/students/{studentId}/payments", body, key ?? Guid.NewGuid().ToString());

    protected async Task<RecordPaymentDto> PayOkAsync(Guid studentId, object body, string? key = null) =>
        await (await PayAsync(studentId, body, key)).ShouldBeAsync<RecordPaymentDto>(HttpStatusCode.Created);

    /// <summary>POSTs a raw JSON body with an optional idempotency key, for malformed-input tests.</summary>
    protected Task<HttpResponseMessage> PayRawAsync(Guid studentId, string json, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/students/{studentId}/payments", UriKind.Relative))
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        return Client.SendAsync(request);
    }

    protected async Task<LedgerDto> LedgerAsync(Guid studentId) =>
        await (await Client.GetAsync(new Uri($"/students/{studentId}", UriKind.Relative))).ShouldBeAsync<LedgerDto>(HttpStatusCode.OK);

    protected Task<long> CounterAsync(BranchDto branch) =>
        ScalarAsync<long>($"SELECT last_serial FROM branch_receipt_counters WHERE branch_id = '{branch.Id}'");

    protected Task<long> PaymentCountAsync() => ScalarAsync<long>("SELECT count(*) FROM payments");

    protected async Task<List<long>> SerialsAsync(BranchDto branch)
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"SELECT serial FROM payments WHERE branch_id = '{branch.Id}' ORDER BY serial", connection);
        var serials = new List<long>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            serials.Add(reader.GetInt64(0));
        }

        return serials;
    }

    protected async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    protected async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Factory.PostgresConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Empties Redis, so the next request has to find an idempotency key in the database.</summary>
    protected async Task FlushRedisAsync()
    {
        var redis = Factory.Services.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>();
        foreach (var endpoint in redis.GetEndPoints())
        {
            await redis.GetServer(endpoint).FlushAllDatabasesAsync();
        }
    }

    protected static Task<string> BodyTextAsync(HttpResponseMessage response) => response.Content.ReadAsStringAsync();

    protected static Task<T?> ReadAsync<T>(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<T>(HttpAssertions.Json);
}
