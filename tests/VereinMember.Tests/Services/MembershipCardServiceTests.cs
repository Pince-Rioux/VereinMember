using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Extensions.Options;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.Tests.Services;

public sealed class MembershipCardServiceTests
{
    [Fact]
    public void CreateCards_SignsActiveMembersAndExpiresAtCalendarYearEnd()
    {
        using var signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var service = CreateService(signingKey);
        var issuedAt = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

        var cards = service.CreateCards(
        [
            new MembershipCardSubject(18, "Lena", "Mitglied", MemberStatus.Active),
            new MembershipCardSubject(19, "Paul", "Passiv", MemberStatus.Passive),
            new MembershipCardSubject(20, "Mara", "Ehemalig", MemberStatus.Former)
        ],
        issuedAt);

        var card = Assert.Single(cards);
        card.MemberNumber.Should().Be(18);
        card.FullName.Should().Be("Lena Mitglied");
        card.IssuedAt.Should().Be(issuedAt);
        card.ExpiresAt.Should().Be(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        card.CenterLabel.Should().Be("2026\nVCN");
        var svg = XDocument.Parse(card.QrSvg).Root!;
        svg.Name.LocalName.Should().Be("svg");
        var viewBox = svg.Attribute("viewBox")?.Value.Split(' ');
        viewBox.Should().NotBeNull();
        viewBox.Should().HaveCount(4);
        int.Parse(viewBox![2]).Should().BeGreaterThan(0);
        int.Parse(viewBox[3]).Should().BeGreaterThan(0);

        var parts = card.QrPayload.Split('.');
        Assert.Equal("VCN1", parts[0]);
        var payloadBytes = DecodeBase64Url(parts[1]);
        var signature = DecodeBase64Url(parts[2]);
        using var payload = JsonDocument.Parse(payloadBytes);
        Assert.Equal(18, payload.RootElement.GetProperty("n").GetInt32());
        Assert.Equal("Lena Mitglied", payload.RootElement.GetProperty("name").GetString());
        Assert.False(payload.RootElement.TryGetProperty("email", out _));
        Assert.True(signingKey.VerifyData(
            payloadBytes,
            signature,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    [Theory]
    [InlineData(2026, 1, 1)]
    [InlineData(2026, 12, 31)]
    public void CreateCards_UsesCalendarYearForIssueDates(int year, int month, int day)
    {
        using var signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var service = CreateService(signingKey);
        var issuedAt = new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero);

        var card = Assert.Single(service.CreateCards(
            [new MembershipCardSubject(18, "Lena", "Mitglied", MemberStatus.Active)],
            issuedAt));

        card.ExpiresAt.Should().Be(new DateTimeOffset(year + 1, 1, 1, 0, 0, 0, TimeSpan.Zero));
        card.CenterLabel.Should().Be($"{year}\nVCN");
    }

    [Fact]
    public void CreateOfflineVerifierHtml_ContainsTrustedPublicKeyAndWorksWithoutExternalAssets()
    {
        using var signingKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var service = CreateService(signingKey);

        var html = service.CreateOfflineVerifierHtml();

        html.Should().Contain(Convert.ToBase64String(signingKey.ExportSubjectPublicKeyInfo()));
        html.Should().Contain("crypto.subtle.verify");
        html.Should().Contain("VCN1");
        html.Should().NotContain("__PUBLIC_KEY__");
        html.Should().NotContain("<script src=");
        html.Should().NotContain("<link rel=\"stylesheet\"");
    }

    [Fact]
    public void CreateCards_WithoutSigningKey_ExplainsRequiredConfiguration()
    {
        var service = new MembershipCardService(Options.Create(new MembershipCardOptions()));

        service.IsConfigured.Should().BeFalse();
        var error = Assert.Throws<InvalidOperationException>(() =>
            service.CreateCards([]));
        error.Message.Should().Contain("MembershipCard:SigningPrivateKey");
    }

    private static MembershipCardService CreateService(ECDsa signingKey)
    {
        var options = Options.Create(new MembershipCardOptions {
            SigningPrivateKey = Convert.ToBase64String(signingKey.ExportPkcs8PrivateKey())
        });
        return new MembershipCardService(options);
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        return Convert.FromBase64String(base64);
    }
}
