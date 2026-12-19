namespace Relay.Core.Features.Auditing;

public interface IAuditContext
{
    string? Note { get; set; }

    Guid? Actor { get; set; }

    /// <summary>
    /// Set by an inline edit: its edit notice waits this long and takes in the same person's further
    /// edits of the task meanwhile, so they go out as one e-mail. Null: sent as soon as possible.
    /// </summary>
    TimeSpan? CoalesceEditNotifications { get; set; }

    void Raise(IDomainEvent domainEvent);

    IReadOnlyList<IDomainEvent> DrainEvents();

    string? DrainNote();
}

public sealed class AuditContext : IAuditContext
{
    private readonly List<IDomainEvent> _events = [];

    public string? Note { get; set; }

    public Guid? Actor { get; set; }

    public TimeSpan? CoalesceEditNotifications { get; set; }

    public void Raise(IDomainEvent domainEvent) => _events.Add(domainEvent);

    public IReadOnlyList<IDomainEvent> DrainEvents()
    {
        if (_events.Count == 0)
            return [];

        var drained = _events.ToList();
        _events.Clear();
        return drained;
    }

    public string? DrainNote()
    {
        var note = Note;
        Note = null;
        return string.IsNullOrWhiteSpace(note) ? null : note;
    }
}
