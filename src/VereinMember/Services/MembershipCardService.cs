using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using QRCoder;

namespace VereinMember.Services;

public sealed class MembershipCardService : IMembershipCardService
{
    private const string TokenPrefix = "VCN1";
    private const string VerifierResourceName = "VereinMember.Services.Assets.offline-card-verifier.html";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly byte[]? _privateKey;

    public MembershipCardService(IOptions<MembershipCardOptions> options)
    {
        var configuredKey = options.Value.SigningPrivateKey;
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            return;
        }

        byte[] keyBytes;
        try
        {
            keyBytes = Convert.FromBase64String(configuredKey);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "MembershipCard:SigningPrivateKey must be a base64-encoded PKCS#8 P-256 private key.",
                exception);
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(keyBytes, out var bytesRead);
            if (bytesRead != keyBytes.Length || key.KeySize != 256 ||
                key.ExportParameters(false).Curve.Oid.Value != "1.2.840.10045.3.1.7")
            {
                throw new InvalidOperationException(
                    "MembershipCard:SigningPrivateKey must contain a P-256 private key.");
            }
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException(
                "MembershipCard:SigningPrivateKey must be a valid base64-encoded PKCS#8 P-256 private key.",
                exception);
        }

        _privateKey = keyBytes;
    }

    public bool IsConfigured => _privateKey is not null;

    public IReadOnlyList<MembershipCard> CreateCards(
        IEnumerable<MembershipCardSubject> members,
        DateTimeOffset? issuedAt = null)
    {
        ArgumentNullException.ThrowIfNull(members);
        EnsureConfigured();

        var issueDate = (issuedAt ?? DateTimeOffset.UtcNow).ToUniversalTime();
        using var key = ImportPrivateKey();

        return members
            .Where(member => member.Status == Models.MemberStatus.Active)
            .OrderBy(member => member.MemberNumber)
            .Select(member => CreateCard(member, issueDate, key))
            .ToArray();
    }

    public string CreateOfflineVerifierHtml()
    {
        EnsureConfigured();

        using var key = ImportPrivateKey();
        var publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        using var resource = typeof(MembershipCardService).Assembly
            .GetManifestResourceStream(VerifierResourceName)
            ?? throw new InvalidOperationException("The offline membership card verifier resource is missing.");
        using var reader = new StreamReader(resource);
        return reader.ReadToEnd().Replace("__PUBLIC_KEY__", publicKey, StringComparison.Ordinal);
    }

    private static MembershipCard CreateCard(
        MembershipCardSubject member,
        DateTimeOffset issuedAt,
        ECDsa key)
    {
        var expiresAt = new DateTimeOffset(
            issuedAt.UtcDateTime.Year + 1,
            1,
            1,
            0,
            0,
            0,
            TimeSpan.Zero);
        var fullName = $"{member.FirstName} {member.LastName}".Trim();
        var payload = new SignedMembershipCardPayload(
            Version: 1,
            Issuer: "VCN",
            MemberNumber: member.MemberNumber,
            FullName: fullName,
            IssuedAtUnixSeconds: issuedAt.ToUnixTimeSeconds(),
            ExpiresAtUnixSeconds: expiresAt.ToUnixTimeSeconds());
        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        var signature = key.SignData(
            payloadBytes,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var token = string.Join(
            '.',
            TokenPrefix,
            Base64UrlEncode(payloadBytes),
            Base64UrlEncode(signature));

        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(token, QRCodeGenerator.ECCLevel.H);
        var qrSvg = new SvgQRCode(qrData).GetGraphic(
            4, "#000000", "#FFFFFF", true, SvgQRCode.SizingMode.ViewBoxAttribute, null);

        return new MembershipCard(
            member.MemberNumber,
            fullName,
            issuedAt,
            expiresAt,
            $"{expiresAt.Year - 1}\nVCN",
            token,
            qrSvg);
    }

    private ECDsa ImportPrivateKey()
    {
        EnsureConfigured();
        var key = ECDsa.Create();
        try
        {
            key.ImportPkcs8PrivateKey(_privateKey!, out _);
            return key;
        }
        catch (CryptographicException)
        {
            key.Dispose();
            throw;
        }
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Membership cards are unavailable. Configure MembershipCard:SigningPrivateKey with a persistent P-256 signing key.");
        }
    }

    private static string Base64UrlEncode(byte[] value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record SignedMembershipCardPayload(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("c")] string Issuer,
        [property: JsonPropertyName("n")] int MemberNumber,
        [property: JsonPropertyName("name")] string FullName,
        [property: JsonPropertyName("iat")] long IssuedAtUnixSeconds,
        [property: JsonPropertyName("exp")] long ExpiresAtUnixSeconds);
}
