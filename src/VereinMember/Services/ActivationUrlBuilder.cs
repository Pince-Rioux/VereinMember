using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace VereinMember.Services;

/// <summary>
/// Builds activation links bound to the configured trusted origin, never to a request Host header.
/// </summary>
public static class ActivationUrlBuilder
{
    public static string Build(IUrlHelper urlHelper, string token, IConfiguration? configuration)
    {
        var configuredBaseUrl = configuration?["Membership:PublicBaseUrl"]
                                ?? configuration?["ClubMembership:PublicBaseUrl"];
        if (!string.IsNullOrWhiteSpace(configuredBaseUrl))
        {
            if (!Uri.TryCreate(configuredBaseUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps &&
                 !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            {
                throw new InvalidOperationException(
                    "Membership:PublicBaseUrl must be an absolute https:// URL (or http://localhost for local development).");
            }

            var baseUri = configuredBaseUrl.TrimEnd('/');
            return $"{baseUri}/Membership/Activate?token={Uri.EscapeDataString(token)}";
        }

        throw new InvalidOperationException("Membership:PublicBaseUrl must be configured for activation links.");
    }
}
