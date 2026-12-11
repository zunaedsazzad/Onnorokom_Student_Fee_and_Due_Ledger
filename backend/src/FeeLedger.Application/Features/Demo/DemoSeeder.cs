using FeeLedger.Application.Common;
using FeeLedger.Application.Common.Abstractions;
using FeeLedger.Application.Features.Branches;
using FeeLedger.Application.Features.Payments;
using FeeLedger.Application.Features.Programs;
using FeeLedger.Application.Features.Students;
using FeeLedger.Domain.Ledger;
using FeeLedger.Domain.Time;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FeeLedger.Application.Features.Demo;

/// <summary>What the demo seed created.</summary>
public sealed record DemoSeedResult(
    int Branches,
    int Programs,
    int FeeChanges,
    int Students,
    int Payments,
    int BackdatedPayments,
    int Reversals);

/// <summary>
/// Demo data for an empty database (FR-CF-05): two weeks of an Udvash/Unmesh coaching centre,
/// replayed day by day. Every event goes through the same validator and handler as the API; the
/// handler gets a clock set to the moment of the event, so admissions, payments and reversals
/// happen on past days with every rule intact (fee snapshots, registration and receipt series,
/// paid ≤ payable, idempotency, the today-or-yesterday backdating rule). The data covers:
/// <list type="bullet">
/// <item>8 branches and 5 programs, with three course fee changes mid-way (older students keep the
/// old fee, D-30).</item>
/// <item>~100 students with mixed discounts (none, 12.5%, a full scholarship), some sharing a
/// mobile (sibling warning), some never paying, some fully paid.</item>
/// <item>Payments on most days, mostly at the admission branch but some at others; some entered the
/// next morning with yesterday's received time.</item>
/// <item>Reversals a few days later, some made at another branch.</item>
/// </list>
/// It is deterministic for a given "now".
/// </summary>
public sealed class DemoSeeder(IServiceScopeFactory scopes, IAppDbContext db, TimeProvider clock, ILogger<DemoSeeder> logger)
    : IHandler
{
    public const int Days = 14;

    private static readonly (string Name, string Code)[] BranchData =
    [
        ("Farmgate", "001"), ("Mirpur", "002"), ("Dhanmondi", "003"), ("Uttara", "004"),
        ("Chattogram GEC", "005"), ("Rajshahi", "006"), ("Sylhet", "007"), ("Khulna", "008"),
    ];

    // Admissions are weighted towards the big Dhaka branches.
    private static readonly int[] BranchWeights = [6, 5, 4, 3, 3, 2, 2, 1];

    private static readonly (string Name, (string Course, long Fee)[] Courses)[] ProgramData =
    [
        ("Udvash SSC 2027 Academic",
            [("Physics", 4500), ("Chemistry", 4500), ("Higher Math", 4500), ("Biology", 4000), ("General Math", 3500), ("English", 3000)]),
        ("Udvash HSC 2027 Academic",
            [("Physics", 6000), ("Chemistry", 6000), ("Biology", 5500), ("Higher Math", 5500), ("English", 3500), ("ICT", 3000)]),
        ("Unmesh Medical Admission 2027",
            [("Biology", 9000), ("Chemistry", 8000), ("Physics", 8000), ("English & GK", 4000), ("Model Test", 3000)]),
        ("Udvash Engineering Admission 2027",
            [("Physics", 9500), ("Chemistry", 8500), ("Higher Math", 9500), ("Model Test", 3500)]),
        ("Udvash Varsity Ka Unit 2027",
            [("Physics", 6500), ("Chemistry", 6500), ("Biology", 6000), ("Higher Math", 6000), ("English", 4000), ("Model Test", 2500)]),
    ];

    /// <summary>(program, course, new fee, day): applied at 08:30 Dhaka on that day of the fortnight.</summary>
    private static readonly (int Program, string Course, long Fee, int Day)[] FeeChangeData =
    [
        (2, "Model Test", 3500, 5),
        (1, "ICT", 3200, 7),
        (3, "Model Test", 4000, 10),
    ];

    private static readonly string[] FirstNames =
    [
        "Rahim", "Karim", "Nusrat", "Farhana", "Sabbir", "Ayesha", "Tanvir", "Imran", "Sharmin", "Arif",
        "Mithila", "Rafiul", "Jannatul", "Shakil", "Rumana", "Nafis", "Priya", "Mahfuz", "Sadia", "Tahmid",
        "Fahim", "Nabila", "Rakib", "Tasnim", "Zarif", "Lamia", "Shuvo", "Anika", "Rifat", "Maliha",
    ];

    private static readonly string[] LastNames =
    [
        "Uddin", "Ahmed", "Jahan", "Akter", "Hossain", "Siddiqua", "Alam", "Kabir", "Sultana", "Chowdhury",
        "Das", "Islam", "Ferdous", "Mahmud", "Haque", "Iqbal", "Saha", "Rahman", "Karim", "Talukder",
    ];

    // About one student in eight has a name in Bangla script (search and receipts must handle it).
    private static readonly string[] BanglaFirstNames = ["তাহমিদ", "মেহজাবিন", "সাকিব", "নুসাইবা", "আরিয়ান", "ফারিহা", "রাফি", "তাসনিম"];

    private static readonly string[] BanglaLastNames = ["হাসান", "রহমান", "ইসলাম", "চৌধুরী", "আহমেদ", "সরকার"];

    private static readonly string[] CashierNames =
    [
        "Salma Akter", "Abir Hasan", "Nusrat Jahan", "Tanvir Ahmed", "Farzana Rahman", "Imran Hossain",
        "Shirin Sultana", "Rakib Islam", "Mitu Begum", "Sohel Rana", "Jannatul Ferdous", "Arif Chowdhury",
        "Ruma Khatun", "Kamrul Hasan", "Lipi Das", "Mahmud Karim",
    ];

    private static readonly decimal[] Discounts = [0, 0, 0, 0, 5, 5, 10, 10, 10, 15, 15, 20, 25, 30, 12.5m, 40, 50];

    private static readonly string[] ReversalReasons =
    [
        "Entered against the wrong student",
        "Cheque bounced; cash not received",
        "Amount typed wrongly (5000 instead of 500)",
        "Duplicate entry; the student paid once",
        "bKash transfer failed after the receipt was issued",
        "Student withdrew the same day; refund approved",
    ];

    private const int StudentCount = 100;

    private enum Kind { Admit, Pay, Reverse }

    private sealed class SeedStudent
    {
        public required int Index { get; init; }
        public required int Program { get; init; }
        public required int Branch { get; init; }
        public required string Name { get; init; }
        public required string Mobile { get; init; }
        public required decimal Discount { get; init; }
        public required int[] Courses { get; init; }
        public Guid Id { get; set; }
        public long Due { get; set; }
    }

    private sealed record Event(DateTimeOffset At, Kind Kind, SeedStudent Student, int Branch,
        double Share = 0, bool PayAll = false, DateTimeOffset? ReceivedAt = null, Guid PaymentId = default,
        string? Reason = null);

    public async Task<DemoSeedResult?> SeedIfEmptyAsync(CancellationToken ct)
    {
        if (await db.Branches.AnyAsync(ct).ConfigureAwait(false))
        {
            logger.LogInformation("Demo seed skipped: the database already has data");
            return null;
        }

        var now = clock.GetUtcNow();
        var today = DhakaTime.Today(clock);
        var firstDay = today.AddDays(-(Days - 1));
        var latest = now.AddMinutes(-2); // nothing is ever in the future
        var todayStart = DhakaTime.DayRangeUtc(today).StartUtc;
        DateTimeOffset At(int day, int hour, int minute)
        {
            var at = DhakaTime.DayRangeUtc(firstDay.AddDays(day)).StartUtc.AddHours(hour).AddMinutes(minute);
            var open = todayStart.AddHours(8);
            var close = todayStart.AddHours(20);
            if (at < open || latest >= close)
            {
                return at;
            }

            // Today's 08:00–20:00 is squeezed into the part of today that has passed, so a seed
            // run early in the morning still gives today's screens something to show.
            var from = latest < open ? todayStart : open;
            var fraction = Math.Min(1, (at - open) / (close - open));
            return from + ((latest - from) * fraction);
        }

        var random = new Random(2027);
        var opening = At(0, 8, 0);

        // Branches and programs exist from the first morning.
        var branches = new List<BranchResponse>();
        foreach (var (name, code) in BranchData)
        {
            branches.Add(await RunAsync<CreateBranchRequest, BranchResponse, CreateBranchHandler>(opening,
                new(name, code), (h, r) => h.HandleAsync(r, ct), ct).ConfigureAwait(false));
        }

        // Two cashiers per branch (EX-02). Tender choices use their own Random, so the rest of the
        // seed (students, amounts, reversals) is exactly what it was before P12.
        var tenderRandom = new Random(12);
        var cashiers = new List<List<CashierResponse>>();
        for (var b = 0; b < branches.Count; b++)
        {
            var list = new List<CashierResponse>();
            foreach (var name in CashierNames.Skip(b * 2 % CashierNames.Length).Take(2))
            {
                var branchId = branches[b].Id;
                list.Add(await RunAsync<CreateCashierRequest, CashierResponse, CreateCashierHandler>(opening,
                    new(name), (h, r) => h.HandleAsync(branchId, r, ct), ct).ConfigureAwait(false));
            }

            cashiers.Add(list);
        }

        var programs = new List<ProgramResponse>();
        foreach (var (name, courses) in ProgramData)
        {
            programs.Add(await RunAsync<CreateProgramRequest, ProgramResponse, CreateProgramHandler>(opening,
                new(name, courses.Select(c => new CreateCourseItem(c.Course, c.Fee)).ToList()),
                (h, r) => h.HandleAsync(r, ct), ct).ConfigureAwait(false));
        }

        // Plan admissions and each student's payments; reversals are planned as payments happen.
        var events = new PriorityQueue<Event, (DateTimeOffset, int)>();
        var order = 0;
        void Schedule(Event e)
        {
            if (e.At <= latest)
            {
                events.Enqueue(e, (e.At, order++));
            }
        }

        var mobiles = new HashSet<string>(StringComparer.Ordinal);
        SeedStudent? previous = null;
        for (var i = 0; i < StudentCount; i++)
        {
            var program = random.Next(ProgramData.Length);
            var courseCount = ProgramData[program].Courses.Length;
            var courses = random.NextDouble() < 0.4
                ? Enumerable.Range(0, courseCount).ToArray()
                : Enumerable.Range(0, courseCount).OrderBy(_ => random.Next()).Take(random.Next(2, courseCount)).Order().ToArray();

            // Every 15th student is a sibling of the previous one: same program and mobile (a warning).
            var sibling = previous is not null && i % 15 == 14;
            var mobile = sibling ? previous!.Mobile : NewMobile(random, mobiles);
            var student = new SeedStudent
            {
                Index = i,
                Program = sibling ? previous!.Program : program,
                Branch = sibling ? previous!.Branch : PickWeighted(random, BranchWeights),
                Name = random.NextDouble() < 0.125
                    ? $"{BanglaFirstNames[random.Next(BanglaFirstNames.Length)]} {BanglaLastNames[random.Next(BanglaLastNames.Length)]}"
                    : $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}",
                Mobile = mobile,
                Discount = i == 37 ? 100 : Discounts[random.Next(Discounts.Length)], // one full scholarship
                Courses = sibling ? previous!.Courses : courses,
            };
            previous = student;

            // Admissions are spread over the fortnight, a little heavier at the start.
            var day = Math.Min(Days - 1, (int)(Math.Pow(random.NextDouble(), 1.3) * Days));
            var admittedAt = At(day, 9 + random.Next(9), random.Next(60));
            Schedule(new Event(admittedAt, Kind.Admit, student, student.Branch));

            var pattern = random.NextDouble();
            var payments = pattern < 0.12 ? 0 : pattern < 0.40 ? random.Next(1, 3) : random.Next(1, 4);
            var payAll = pattern is >= 0.12 and < 0.40; // these students end fully paid
            var at = admittedAt.AddMinutes(random.Next(3, 25)); // most pay something at admission
            for (var p = 0; p < payments; p++)
            {
                if (p > 0)
                {
                    at = At(Math.Min(Days - 1, DayIndex(at, firstDay) + random.Next(1, 6)), 9 + random.Next(9), random.Next(60));
                }

                var branch = random.NextDouble() < 0.15 ? random.Next(BranchData.Length) : student.Branch;
                var last = p == payments - 1;
                // About one in ten is entered the next morning with yesterday's received time (BR-14).
                var backdated = p > 0 && random.NextDouble() < 0.1;
                var recordedAt = backdated ? At(DayIndex(at, firstDay) + 1, 9, random.Next(5, 50)) : at;
                Schedule(new Event(recordedAt, Kind.Pay, student, branch, Share: 0.25 + (random.NextDouble() * 0.45),
                    PayAll: payAll && last, ReceivedAt: backdated ? at : null));
            }
        }

        int admittedCount = 0, paymentCount = 0, backdatedCount = 0, reversalCount = 0, feeChanges = 0;
        var pendingFeeChanges = new Queue<(int Program, string Course, long Fee, int Day)>(FeeChangeData.OrderBy(f => f.Day));

        while (events.TryDequeue(out var e, out _))
        {
            // Fee changes take effect at 08:30 on their day, before that day's admissions.
            while (pendingFeeChanges.TryPeek(out var change) && At(change.Day, 8, 30) <= e.At)
            {
                pendingFeeChanges.Dequeue();
                var courseId = programs[change.Program].Courses.Single(c => c.Name == change.Course).Id;
                await RunAsync<ChangeCourseFeeRequest, CourseResponse, ChangeCourseFeeHandler>(At(change.Day, 8, 30),
                    new(change.Fee), (h, r) => h.HandleAsync(courseId, r, ct), ct).ConfigureAwait(false);
                feeChanges++;

                // Re-read the program so later admissions see the new fee.
                await using var scope = scopes.CreateAsyncScope();
                programs[change.Program] = await scope.ServiceProvider.GetRequiredService<GetProgramHandler>()
                    .HandleAsync(programs[change.Program].Id, ct).ConfigureAwait(false);
            }

            var s = e.Student;
            switch (e.Kind)
            {
                case Kind.Admit:
                    {
                        var program = programs[s.Program];
                        var admission = await RunAsync<AdmitStudentRequest, AdmissionResponse, AdmitStudentHandler>(e.At,
                            new(s.Name, s.Mobile, program.Id, s.Courses.Select(c => program.Courses[c].Id).ToList(), s.Discount,
                                branches[s.Branch].Id),
                            (h, r) => h.HandleAsync(r, ct), ct).ConfigureAwait(false);
                        s.Id = admission.Student.Id;
                        s.Due = admission.Student.Due;
                        admittedCount++;
                        break;
                    }

                case Kind.Pay when s.Id != Guid.Empty && s.Due > 0:
                    {
                        var amount = e.PayAll ? s.Due : Math.Clamp(RoundTo500(s.Due * e.Share), Math.Min(500, s.Due), s.Due);
                        var outcome = await RunAsync<RecordPaymentRequest, RecordPaymentOutcome, RecordPaymentHandler>(e.At,
                            Tender(amount, e.ReceivedAt, branches[e.Branch].Id, cashiers[e.Branch], tenderRandom, paymentCount),
                            (h, r) => h.HandleAsync(s.Id, $"demo-seed-payment-{paymentCount + 1}", r, ct), ct).ConfigureAwait(false);
                        s.Due = outcome.Response.Due;
                        paymentCount++;
                        backdatedCount += e.ReceivedAt is null ? 0 : 1;

                        // About one payment in fifteen is reversed 1 hour to 3 days later, half of them elsewhere.
                        if (random.NextDouble() < 0.07)
                        {
                            var reversingBranch = random.NextDouble() < 0.5 ? random.Next(BranchData.Length) : e.Branch;
                            Schedule(new Event(e.At.AddHours(1 + random.Next(72)), Kind.Reverse, s, reversingBranch,
                                PaymentId: outcome.Response.Payment.Id, Reason: ReversalReasons[random.Next(ReversalReasons.Length)]));
                        }

                        break;
                    }

                case Kind.Reverse:
                    {
                        var outcome = await RunAsync<ReversePaymentRequest, ReversePaymentOutcome, ReversePaymentHandler>(e.At,
                            new(e.Reason, branches[e.Branch].Id,
                                cashiers[e.Branch][tenderRandom.Next(cashiers[e.Branch].Count)].Id),
                            (h, r) => h.HandleAsync(e.PaymentId, $"demo-seed-reversal-{reversalCount + 1}", r, ct), ct)
                            .ConfigureAwait(false);
                        s.Due = outcome.Response.Due;
                        reversalCount++;
                        break;
                    }
            }
        }

        var result = new DemoSeedResult(branches.Count, programs.Count, feeChanges, admittedCount, paymentCount,
            backdatedCount, reversalCount);
        logger.LogInformation(
            "Demo seed created {Branches} branches, {Programs} programs, {FeeChanges} fee changes, {Students} students, " +
            "{Payments} payments ({Backdated} backdated) and {Reversals} reversals over {Days} days",
            result.Branches, result.Programs, result.FeeChanges, result.Students, result.Payments,
            result.BackdatedPayments, result.Reversals, Days);
        return result;
    }

    /// <summary>
    /// Validates like the endpoint filter, then calls a fresh handler in its own scope whose clock
    /// reads <paramref name="at"/>, as if a cashier did it at that moment.
    /// </summary>
    private async Task<TResponse> RunAsync<TRequest, TResponse, THandler>(DateTimeOffset at, TRequest request,
        Func<THandler, TRequest, Task<TResponse>> handle, CancellationToken ct)
        where THandler : class
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await services.GetRequiredService<IValidator<TRequest>>().ValidateAndThrowAsync(request, ct).ConfigureAwait(false);
        var handler = ActivatorUtilities.CreateInstance<THandler>(services, new FixedClock(at));
        return await handle(handler, request).ConfigureAwait(false);
    }

    private static int DayIndex(DateTimeOffset instant, DateOnly firstDay) =>
        DhakaTime.DateOf(instant).DayNumber - firstDay.DayNumber;

    /// <summary>About three in four payments are cash; the rest are mobile, card or bank with an id.</summary>
    private static RecordPaymentRequest Tender(long amount, DateTimeOffset? receivedAt, Guid branchId,
        List<CashierResponse> cashiers, Random random, int index)
    {
        var cashier = cashiers[random.Next(cashiers.Count)].Id;
        var roll = random.NextDouble();
        if (roll < 0.75)
        {
            return new(amount, receivedAt, branchId, CashierId: cashier);
        }

        string[] others = [PaymentMethod.BKash, PaymentMethod.BKash, PaymentMethod.Nagad, PaymentMethod.Rocket,
            PaymentMethod.Card, PaymentMethod.Bank];
        var method = others[random.Next(others.Length)];
        return new(amount, receivedAt, branchId, method, $"DM{index + 1:D5}{(char)('A' + random.Next(26))}", cashier);
    }

    private static long RoundTo500(double amount) => (long)Math.Round(amount / 500) * 500;

    private static int PickWeighted(Random random, int[] weights)
    {
        var roll = random.Next(weights.Sum());
        for (var i = 0; i < weights.Length; i++)
        {
            roll -= weights[i];
            if (roll < 0)
            {
                return i;
            }
        }

        return weights.Length - 1;
    }

    private static string NewMobile(Random random, HashSet<string> used)
    {
        string mobile;
        do
        {
            mobile = $"01{random.Next(3, 10)}{random.Next(0, 100_000_000):D8}";
        }
        while (!used.Add(mobile));
        return mobile;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
