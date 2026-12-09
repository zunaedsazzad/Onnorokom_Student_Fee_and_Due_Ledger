namespace FeeLedger.Domain.Common;

/// <summary>Base type for aggregate roots and entities identified by a <see cref="Guid"/>.</summary>
public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
}
