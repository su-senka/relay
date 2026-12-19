namespace Relay.Core.Contracts.Wopi;

public interface IWopiEditorUrlResolver
{
    Task<string?> GetEditUrlAsync(string extension, CancellationToken cancellationToken = default);
}
