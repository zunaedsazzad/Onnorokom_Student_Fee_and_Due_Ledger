using FeeLedger.Application.Common.Idempotency;

namespace FeeLedger.UnitTests.Application;

public class IdempotencyKeyTests
{
    [Theory]
    [InlineData("3f2b8c1e-5d4a-4b9e-8c7f-1a2b3c4d5e6f", true)]
    [InlineData("a", true)]
    [InlineData("pay_2026-12-10/0001", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("has space", false)]
    [InlineData("tab\there", false)]
    [InlineData("বাংলা", false)]
    public void Keys_are_1_to_64_visible_ascii_characters(string? key, bool valid) =>
        Assert.Equal(valid, IdempotencyKey.IsValid(key));

    [Fact]
    public void Keys_longer_than_64_characters_are_refused()
    {
        Assert.True(IdempotencyKey.IsValid(new string('k', 64)));
        Assert.False(IdempotencyKey.IsValid(new string('k', 65)));
    }

    [Fact]
    public void The_same_instant_in_another_offset_is_the_same_request()
    {
        var student = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var dhaka = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(6));

        Assert.Equal(
            IdempotencyKey.Fingerprint(student, 5000L, dhaka, branch),
            IdempotencyKey.Fingerprint(student, 5000L, dhaka.ToUniversalTime(), branch));
    }

    [Fact]
    public void Any_change_to_the_request_changes_the_fingerprint()
    {
        var student = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);
        var original = IdempotencyKey.Fingerprint(student, 5000L, at, branch);

        Assert.Equal(64, original.Length);
        Assert.NotEqual(original, IdempotencyKey.Fingerprint(student, 5001L, at, branch));
        Assert.NotEqual(original, IdempotencyKey.Fingerprint(student, 5000L, null, branch));
        Assert.NotEqual(original, IdempotencyKey.Fingerprint(student, 5000L, at, Guid.NewGuid()));
        Assert.NotEqual(original, IdempotencyKey.Fingerprint(Guid.NewGuid(), 5000L, at, branch));
    }
}
