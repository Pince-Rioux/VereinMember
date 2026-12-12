using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace VereinMember.Services;

/// <summary>
/// Builds membership account links from the configured trusted origin, never from a request Host header.
/// </summary>
public static class ActivationUrlBuilder
{
    public static string Build(IUrlHelper urlHelper, string token, IConfiguration? configuration)
    {
        var baseUri = GetTrustedBaseUrl(configuration);
        return $"{baseUri}/Membership/Activate?token={Uri.EscapeDataString(token)}";
    }

    public static string BuildPasswordReset(string email, string token, IConfiguration? configuration)
    {
        var baseUri = GetTrustedBaseUrl(configuration);
        return $"{baseUri}/Membership/ResetPassword?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
    }

    private static string GetTrustedBaseUrl(IConfiguration? configuration)
    {
        var configuredBaseUrl = configuration?["Membership:PublicBaseUrl"]
                                ?? configuration?["ClubMembership:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(configuredBaseUrl) ||
            !Uri.TryCreate(configuredBaseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps &&
             !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException(
                "Membership:PublicBaseUrl must be an absolute https:// URL (or http://localhost for local development).");
        }

        return configuredBaseUrl.TrimEnd('/');
    }
}
