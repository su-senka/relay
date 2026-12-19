using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Wopi;

namespace Relay.Infra.Wopi;

public class WopiTokenService(IOptions<WopiOptions> options) : IWopiTokenService
{
    public string IssueToken(WopiTokenPayload payload)
    {
        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        var encodedPayload = Base64UrlEncode(payloadBytes);
        var signature = Base64UrlEncode(Sign(payloadBytes));

        return $"{encodedPayload}.{signature}";
    }

    public WopiTokenPayload? ValidateToken(string token)
    {
        if (string.IsNullOrWhiteSpace(options.Value.TokenSecret))
            return null;

        if (string.IsNullOrWhiteSpace(token))
            return null;

        var parts = token.Split('.');
        if (parts.Length != 2)
            return null;

        byte[] payloadBytes;
        byte[] signature;
        try
        {
            payloadBytes = Base64UrlDecode(parts[0]);
            signature = Base64UrlDecode(parts[1]);
        }
        catch (FormatException)
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(signature, Sign(payloadBytes)))
            return null;

        WopiTokenPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<WopiTokenPayload>(payloadBytes);
        }
        catch (JsonException)
        {
            return null;
        }

        return payload is null || payload.ExpiresAt <= DateTimeOffset.UtcNow ? null : payload;
    }

    private byte[] Sign(byte[] payloadBytes)
    {
        var secret = options.Value.TokenSecret;
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("Wopi:TokenSecret must be configured to issue or validate WOPI tokens.");

        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payloadBytes);
    }

    private static string Base64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '='));
    }
}
