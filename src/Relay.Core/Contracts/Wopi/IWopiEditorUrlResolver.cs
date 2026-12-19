namespace Relay.Core.Contracts.Wopi;

public interface IWopiEditorUrlResolver
{
    Task<string?> GetEditUrlAsync(string extension, CancellationToken cancellationToken = default);

    /// <summary>The discovery's "view" action for the extension, else its "edit" action (the
    /// session is read-only either way: the token carries no write). Null when Collabora cannot
    /// open the type.</summary>
    Task<string?> GetViewUrlAsync(string extension, CancellationToken cancellationToken = default);
}
