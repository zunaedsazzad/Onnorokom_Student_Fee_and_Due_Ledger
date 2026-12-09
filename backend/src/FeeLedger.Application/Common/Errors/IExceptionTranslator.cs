namespace FeeLedger.Application.Common.Errors;

/// <summary>
/// Turns infrastructure exceptions (e.g. a PostgreSQL unique violation from a race) into
/// client-facing <see cref="AppException"/>s. Returns <c>null</c> when it does not recognise the error.
/// </summary>
public interface IExceptionTranslator
{
    AppException? Translate(Exception exception);
}
