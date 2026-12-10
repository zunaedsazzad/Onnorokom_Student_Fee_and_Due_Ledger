using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Application.Features.Payments;
using FeeLedger.Application.Features.Programs;
using FeeLedger.Application.Features.Students;
using FeeLedger.Domain.Time;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FeeLedger.Application.Features.Demo;

/// <summary>What the demo seed created.</summary>
public sealed record DemoSeedResult(int Branches, int Programs, int Students, int Payments, int Reversals);

/// <summary>
/// Demo data for an empty database (FR-CF-05). Every row goes through the same validator and
/// handler as the API, so fee snapshots, registration numbers, receipt series, idempotency and the
/// backdating rule all apply. Payments are spread over yesterday and today (the furthest back the
/// backdating rule allows), so both days have a collection report; two of yesterday's payments are
/// reversed today, one of them at another branch.
/// </summary>
public sealed class DemoSeeder(IServiceProvider services, IAppDbContext db, TimeProvider clock, ILogger<DemoSeeder> logger)
    : IHandler
{
    private sealed record Admission(string Name, string Mobile, int Program, int[] Courses, decimal Discount, int Branch,
        long[] Paid, int[] PaidAt);

    // Program 0: HSC 2027 Academic; program 1: Medical Admission 2027. Paid amounts are taken in
    // order: the first yesterday, the rest today, at the branch listed in PaidAt.
    private static readonly Admission[] Students =
    [
        new("Rahim Uddin", "01712345601", 0, [0, 1, 2, 3], 10, 0, [10000, 5000], [0, 0]),
        new("Karim Ahmed", "01812345602", 0, [0, 1, 3], 0, 0, [17500], [0]),
        new("Nusrat Jahan", "01912345603", 0, [0, 1, 2], 15, 1, [6000], [1]),
        new("তাহমিদ হাসান", "01512345604", 0, [0, 3], 5, 1, [], []),
        new("Farhana Akter", "01612345605", 1, [0, 1, 2, 3], 20, 2, [12000, 10400], [2, 2]),
        new("Sabbir Hossain", "01312345606", 1, [0, 1, 2], 10, 2, [8000], [2]),
        new("Ayesha Siddiqua", "01712345607", 1, [0, 3], 0, 0, [12000], [0]),
        new("মেহজাবিন রহমান", "01812345608", 0, [1, 2], 25, 0, [3000, 2000], [0, 1]),
        new("Tanvir Alam", "01912345609", 0, [0, 1, 2, 3], 12.5m, 1, [5000], [1]),
        new("Imran Kabir", "01512345610", 1, [0, 1, 2, 3], 5, 1, [], []),
        new("Sharmin Sultana", "01612345611", 1, [1, 2], 15, 2, [7000, 6600], [2, 0]),
        new("Arif Chowdhury", "01312345612", 0, [0], 0, 2, [6000], [2]),
        new("Mithila Das", "01712345613", 0, [0, 1], 30, 0, [4000], [0]),
        new("Rafiul Islam", "01812345614", 1, [0, 1, 3], 10, 0, [9000], [0]),
        new("Jannatul Ferdous", "01912345615", 1, [0, 2], 0, 1, [], []),
        new("Shakil Mahmud", "01512345616", 0, [2, 3], 8, 1, [5000, 3000], [1, 1]),
        new("Rumana Haque", "01612345617", 0, [0, 1, 2, 3], 20, 2, [8000], [2]),
        new("Nafis Iqbal", "01312345618", 1, [0, 1, 2, 3], 25, 2, [10000], [2]),
        new("Priya Saha", "01712345619", 0, [1, 3], 0, 0, [], []),
        new("Mahfuz Rahman", "01812345620", 1, [3], 0, 1, [3000], [1]),
    ];

    public async Task<DemoSeedResult?> SeedIfEmptyAsync(CancellationToken ct)
    {
        if (await db.Branches.AnyAsync(ct).ConfigureAwait(false))
        {
            logger.LogInformation("Demo seed skipped: the database already has data");
            return null;
        }

        var branches = new List<BranchResponse>();
        foreach (var (name, code) in new[] { ("Farmgate", "001"), ("Mirpur", "002"), ("Chattogram GEC", "003") })
        {
            branches.Add(await Run<CreateBranchRequest, BranchResponse>(new(name, code),
                (h, r) => h.GetRequiredService<CreateBranchHandler>().HandleAsync(r, ct), ct).ConfigureAwait(false));
        }

        var programs = new List<ProgramResponse>();
        foreach (var (name, courses) in new[]
                 {
                     ("HSC 2027 Academic", new[] { ("Physics", 6000m), ("Chemistry", 6000m), ("Biology", 5500m), ("Higher Math", 5500m) }),
                     ("Medical Admission 2027", new[] { ("Biology", 9000m), ("Chemistry", 8000m), ("Physics", 8000m), ("Model Test", 3000m) }),
                 })
        {
            var request = new CreateProgramRequest(name, courses.Select(c => new CreateCourseItem(c.Item1, c.Item2)).ToList());
            programs.Add(await Run<CreateProgramRequest, ProgramResponse>(request,
                (h, r) => h.GetRequiredService<CreateProgramHandler>().HandleAsync(r, ct), ct).ConfigureAwait(false));
        }

        // Yesterday's payments at fixed office hours; today's a few minutes before now, so none is
        // in the future whatever time the API starts.
        var now = clock.GetUtcNow();
        var yesterday = DhakaTime.DayRangeUtc(DhakaTime.Today(clock).AddDays(-1)).StartUtc;
        var payments = new List<(Guid Id, int Branch)>();
        var key = 0;
        for (var i = 0; i < Students.Length; i++)
        {
            var s = Students[i];
            var program = programs[s.Program];
            var admission = await Run<AdmitStudentRequest, AdmissionResponse>(
                new(s.Name, s.Mobile, program.Id, s.Courses.Select(c => program.Courses[c].Id).ToList(), s.Discount,
                    branches[s.Branch].Id),
                (h, r) => h.GetRequiredService<AdmitStudentHandler>().HandleAsync(r, ct), ct).ConfigureAwait(false);

            for (var p = 0; p < s.Paid.Length; p++)
            {
                var receivedAt = p == 0
                    ? yesterday.AddHours(10).AddMinutes(i * 17) // 10:00–15:23 Dhaka
                    : now.AddMinutes(-(Students.Length - i) * 3);
                var branch = branches[s.PaidAt[p]];
                var outcome = await Run<RecordPaymentRequest, RecordPaymentOutcome>(
                    new(s.Paid[p], receivedAt, branch.Id),
                    (h, r) => h.GetRequiredService<RecordPaymentHandler>()
                        .HandleAsync(admission.Student.Id, $"demo-seed-payment-{++key}", r, ct), ct).ConfigureAwait(false);
                if (p == 0)
                {
                    payments.Add((outcome.Response.Payment.Id, s.PaidAt[p]));
                }
            }
        }

        // Reverse two of yesterday's payments today: one at its own branch, one at another (D-46).
        var reversals = new[]
        {
            (Payment: payments[1].Id, Branch: branches[payments[1].Branch], Reason: "Entered against the wrong student"),
            (Payment: payments[5].Id, Branch: branches[(payments[5].Branch + 1) % branches.Count],
                Reason: "Cheque bounced; cash not received"),
        };
        foreach (var (paymentId, branch, reason) in reversals)
        {
            await Run<ReversePaymentRequest, ReversePaymentOutcome>(new(reason, branch.Id),
                (h, r) => h.GetRequiredService<ReversePaymentHandler>()
                    .HandleAsync(paymentId, $"demo-seed-reversal-{paymentId:N}", r, ct), ct).ConfigureAwait(false);
        }

        var result = new DemoSeedResult(branches.Count, programs.Count, Students.Length,
            Students.Sum(s => s.Paid.Length), reversals.Length);
        logger.LogInformation("Demo seed created {Branches} branches, {Programs} programs, {Students} students, " +
            "{Payments} payments and {Reversals} reversals", result.Branches, result.Programs, result.Students,
            result.Payments, result.Reversals);
        return result;
    }

    /// <summary>Validates like the endpoint filter, then calls the handler.</summary>
    private async Task<TResponse> Run<TRequest, TResponse>(TRequest request,
        Func<IServiceProvider, TRequest, Task<TResponse>> handle, CancellationToken ct)
    {
        await services.GetRequiredService<IValidator<TRequest>>().ValidateAndThrowAsync(request, ct).ConfigureAwait(false);
        return await handle(services, request).ConfigureAwait(false);
    }
}
