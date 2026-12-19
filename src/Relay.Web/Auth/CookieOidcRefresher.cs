using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Relay.Web.Auth;

internal sealed class CookieOidcRefresher(
    IOptionsMonitor<OpenIdConnectOptions> oidcOptionsMonitor,
    ILogger<CookieOidcRefresher> logger)
{
    private readonly OpenIdConnectProtocolValidator _oidcTokenValidator = new()
    {
        RequireNonce = false
    };

    public async Task ValidateOrRefreshCookieAsync(CookieValidatePrincipalContext validateContext, string oidcScheme)
    {
        var accessTokenExpirationText = validateContext.Properties.GetTokenValue("expires_at");

        if (!DateTimeOffset.TryParse(accessTokenExpirationText, out var accessTokenExpiration))
            return;

        var oidcOptions = oidcOptionsMonitor.Get(oidcScheme);

        var now = oidcOptions.TimeProvider!.GetUtcNow();

        if (!TokenRefreshPolicy.IsDue(now, accessTokenExpiration))
        {
            return;
        }

        OpenIdConnectConfiguration oidcConfiguration;
        string refreshJson;

        try
        {
            oidcConfiguration = await oidcOptions.ConfigurationManager!.GetConfigurationAsync(validateContext.HttpContext.RequestAborted);
            var tokenEndpoint = oidcConfiguration.TokenEndpoint ?? throw new InvalidOperationException("Cannot refresh cookie. TokenEndpoint missing!");

            using var refreshResponse = await oidcOptions.Backchannel.PostAsync(tokenEndpoint,
                new FormUrlEncodedContent(new Dictionary<string, string?>()
                {
                    ["grant_type"] = "refresh_token",
                    ["client_id"] = oidcOptions.ClientId,
                    ["client_secret"] = oidcOptions.ClientSecret,
                    ["scope"] = string.Join(" ", oidcOptions.Scope),
                    ["refresh_token"] = validateContext.Properties.GetTokenValue("refresh_token"),
                }),
                validateContext.HttpContext.RequestAborted
            );

            if (!refreshResponse.IsSuccessStatusCode)
            {
                // 4xx: the session is gone (revoked, expired). 5xx: the identity provider is struggling.
                if ((int)refreshResponse.StatusCode >= 500)
                    throw new HttpRequestException($"Token endpoint answered {(int)refreshResponse.StatusCode}.", null, refreshResponse.StatusCode);

                validateContext.RejectPrincipal();
                return;
            }

            refreshJson = await refreshResponse.Content.ReadAsStringAsync(validateContext.HttpContext.RequestAborted);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException
                                   && !validateContext.HttpContext.RequestAborted.IsCancellationRequested)
        {
            // PERF-02: a short Keycloak or AD outage must not turn every request into a 500 while the
            // current token is still valid. The next request tries the refresh again.
            if (TokenRefreshPolicy.KeepOnFailure(now, accessTokenExpiration))
            {
                logger.LogWarning(ex, "Token refresh failed; the session continues with the current token, which is valid until {ExpiresAt}.", accessTokenExpiration);
                return;
            }

            logger.LogWarning(ex, "Token refresh failed and the access token has expired; the session is rejected.");
            validateContext.RejectPrincipal();
            return;
        }

        var message = new OpenIdConnectMessage(refreshJson);

        var validationParameters = oidcOptions.TokenValidationParameters.Clone();

        if (oidcOptions.ConfigurationManager is BaseConfigurationManager baseConfigurationManager)
        {
            validationParameters.ConfigurationManager = baseConfigurationManager;
        }
        else
        {
            validationParameters.ValidIssuer = oidcConfiguration.Issuer;
            validationParameters.IssuerSigningKeys = oidcConfiguration.SigningKeys;
        }

        var validationResult = await oidcOptions.TokenHandler.ValidateTokenAsync(message.IdToken, validationParameters);

        if (!validationResult.IsValid)
        {
            validateContext.RejectPrincipal();
            return;
        }

        var validatedIdToken = JwtSecurityTokenConverter.Convert(validationResult.SecurityToken as JsonWebToken);
        validatedIdToken.Payload["nonce"] = null;
        _oidcTokenValidator.ValidateTokenResponse(new()
        {
            ProtocolMessage = message,
            ClientId = oidcOptions.ClientId,
            ValidatedIdToken = validatedIdToken
        });

        validateContext.ShouldRenew = true;
        validateContext.ReplacePrincipal(new ClaimsPrincipal(validationResult.ClaimsIdentity));

        var expiresIn = int.Parse(message.ExpiresIn, NumberStyles.Integer, CultureInfo.InvariantCulture);
        var expiresAt = now + TimeSpan.FromSeconds(expiresIn);
        validateContext.Properties.StoreTokens([
            new() { Name = "access_token", Value = message.AccessToken },
            new() { Name = "id_token", Value = message.IdToken },
            new() { Name = "refresh_token", Value = message.RefreshToken },
            new() { Name = "token_type", Value = message.TokenType },
            new() { Name = "expires_at", Value = expiresAt.ToString("o", CultureInfo.InvariantCulture) },
        ]);
    }
}
