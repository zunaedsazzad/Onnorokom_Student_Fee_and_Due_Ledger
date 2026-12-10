using FeeLedger.Domain.Programs;
using FeeLedger.Domain.Students;
using FluentValidation;

namespace FeeLedger.Application.Common.Validation;

/// <summary>Reusable rules shared by request validators (server is the authority, NFR-09).</summary>
public static class RuleBuilderExtensions
{
    /// <summary>Money is whole taka (BR-01). Request DTOs use <c>decimal</c> so 1500.50 gets a field error.</summary>
    public static IRuleBuilderOptions<T, decimal> WholeTaka<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.Must(value => decimal.Truncate(value) == value)
            .WithMessage("{PropertyName} must be a whole number of taka.");

    /// <inheritdoc cref="WholeTaka{T}(IRuleBuilder{T, decimal})"/>
    public static IRuleBuilderOptions<T, decimal?> WholeTaka<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.Must(value => value is null || decimal.Truncate(value.Value) == value.Value)
            .WithMessage("{PropertyName} must be a whole number of taka.");

    /// <summary>A course fee: whole taka from 0 to <see cref="Course.MaxFee"/> (FR-PG-02, BR-01).</summary>
    public static IRuleBuilderOptions<T, decimal> FeeAmount<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.InclusiveBetween(0, Course.MaxFee)
            .WithMessage("{PropertyName} must be between 0 and 10,000,000 taka.")
            .WholeTaka();

    /// <summary>At most two decimal places, e.g. a discount percent of 33.33 (BR-02).</summary>
    public static IRuleBuilderOptions<T, decimal> MaxTwoDecimals<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.Must(value => decimal.Round(value, 2) == value)
            .WithMessage("{PropertyName} can have at most 2 decimal places.");

    /// <summary>Bangladeshi mobile number; see <see cref="MobileNumber"/>.</summary>
    public static IRuleBuilderOptions<T, string?> BangladeshiMobile<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => MobileNumber.TryNormalize(value, out _))
            .WithMessage("{PropertyName} must be a Bangladeshi mobile number like 01712345678.");
}
