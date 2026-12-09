namespace FeeLedger.Application.Common;

/// <summary>
/// Marker for use-case handlers. Every non-abstract implementation in this assembly is registered
/// as a scoped service, and endpoints inject the concrete handler they need.
/// </summary>
#pragma warning disable CA1040 // Intentional marker interface used for assembly scanning.
public interface IHandler;
#pragma warning restore CA1040
