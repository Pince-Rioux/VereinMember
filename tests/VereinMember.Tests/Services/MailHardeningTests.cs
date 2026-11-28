using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VereinMail;
using VereinMember.Areas.Membership.Pages;
using VereinMember.Areas.Membership.Pages.Members;
using VereinMember.Areas.Membership.ViewModels;
using VereinMember.Extensions;
using VereinMember.Tests.Fixtures;

namespace VereinMember.Tests.Services;

[Collection("StaticMembershipState")]
public sealed class MailHardeningTests : IDisposable
{
    private readonly ServiceProvider _provider = TestDataBuilder.CreateServiceProvider("MailHardening", s =>
    {
        s.AddDataProtection();
        s.AddIdentityCore<MembershipUser>().AddEntityFrameworkStores<MembershipDbContext>();
    });

    public void Dispose() => _provider.Dispose();

    private static IConfiguration Config(params (string Key, string? Value)[] entries)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:ClubMembershipDb"] = "Server=localhost;Database=Dummy;",
            ["MembershipEncryption:Key"] = TestEncryptionKey.Value,
            ["ClubMembership:PublicBaseUrl"] = "https://verein.example"
        };
        foreach (var (key, value) in entries) values[key] = value;
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("smtpp")]
    public void MailMode_MustBeExplicitAndRecognized(string? mode)
    {
        var services = new ServiceCollection();
        var act = () => services.AddVereinMember(Config(("MembershipMail:Mode", mode)));
        act.Should().Throw<InvalidOperationException>().WithMessage("*MembershipMail:Mode*");
        services.Should().BeEmpty();
    }

    [Theory]
    [InlineData("None", "false", "true")]
    [InlineData("StartTlsWhenAvailable", "false", "true")]
    [InlineData("StartTls", "true", "true")]
    [InlineData("StartTls", "false", "false")]
    [InlineData("999", "false", "true")]
    public void Smtp_RejectsInsecureOrUnknownSettings(string security, string allowInsecure, string verify)
    {
        var act = () => new ServiceCollection().AddVereinMember(Config(
            ("MembershipMail:Mode", "smtp"), ("MembershipMail:Smtp:Server", "localhost"),
            ("MembershipMail:Smtp:Security", security), ("MembershipMail:Smtp:AllowInsecure", allowInsecure),
            ("MembershipMail:Smtp:VerifyServerCertificate", verify)));
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("StartTls")]
    [InlineData("SslOnConnect")]
    public void Smtp_AllowsRequiredVerifiedTls(string security)
    {
        var services = new ServiceCollection();
        services.AddVereinMember(Config(("MembershipMail:Mode", "smtp"),
            ("MembershipMail:Smtp:Server", "smtp.example"), ("MembershipMail:Smtp:Security", security)));
        services.Should().Contain(d => d.ServiceType == typeof(IEmailSender) && d.ImplementationType == typeof(SmtpEmailSender));
    }

    [Fact]
    public async Task ExplicitLogMode_DoesNotClaimDelivery()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddVereinMember(Config(("MembershipMail:Mode", "log")));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var act = () => sender.SendAsync("to@example.com", "subject", "body");
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://evil.example")]
    [InlineData("https://good.example?x=1")]
    [InlineData("https://user:password@good.example")]
    public void ActivationUrl_RejectsMissingOrUntrustedOrigin(string? origin)
    {
        var url = new Mock<IUrlHelper>();
        var act = () => ActivationUrlBuilder.Build(url.Object, "secret", Config(("ClubMembership:PublicBaseUrl", origin)));
        act.Should().Throw<InvalidOperationException>();
        url.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PublicRegistration_MailException_DoesNotRecreateMemberOrClaimNotSent()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        var fee = TestDataBuilder.AdultFee();
        db.MembershipFees.Add(fee);
        await db.SaveChangesAsync();
        var account = new Mock<IMemberAccountService>();
        account.Setup(x => x.SendInvitationEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new IOException("connection lost after DATA"));
        var http = new DefaultHttpContext();
        var model = new RegisterModel(scope.ServiceProvider.GetRequiredService<IMemberService>(),
            scope.ServiceProvider.GetRequiredService<IInvitationService>(), account.Object,
            scope.ServiceProvider.GetRequiredService<IValidator<Member>>(), db, configuration: Config())
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, Mock.Of<ITempDataProvider>()),
            Url = Mock.Of<IUrlHelper>(),
            Input = new RegisterModel.RegisterInputModel
            {
                FirstName = "Anna", LastName = "Beispiel", Email = "anna@example.com",
                BirthDay = 15, BirthMonth = 4, BirthYear = 1992, MembershipFeeId = fee.Id,
                BankIban = "DE89370400440532013000", PrivacyConsented = true, SepaMandateConsented = true
            }
        };
        var result = await model.OnPostAsync();
        result.Should().BeOfType<RedirectToPageResult>().Which.PageName.Should().Be("RegisterConfirmation");
        model.TempData["InvitationUnconfirmed"].Should().Be(true);
        (await db.Members.CountAsync()).Should().Be(1);
        account.Verify(x => x.SendInvitationEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task FamilyCreate_FailedFirstSend_ContinuesWithOtherMembers()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        var fee = TestDataBuilder.FamilyFee();
        db.MembershipFees.Add(fee);
        await db.SaveChangesAsync();
        var account = new Mock<IMemberAccountService>();
        account.Setup(x => x.SendInvitationEmailAsync("parent@example.com", It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new IOException("unknown"));
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "editor")], "Test")) };
        var model = new CreateModel(scope.ServiceProvider.GetRequiredService<IMemberService>(),
            scope.ServiceProvider.GetRequiredService<IInvitationService>(), account.Object,
            scope.ServiceProvider.GetRequiredService<IValidator<Member>>(), db, Config())
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, Mock.Of<ITempDataProvider>()), Url = Mock.Of<IUrlHelper>(),
            Input = new CreateModel.CreateMemberInputModel
            {
                FirstName = "Sabine", LastName = "Weber", Email = "parent@example.com", BirthDay = 4,
                BirthMonth = 9, BirthYear = 1984, MembershipFeeId = fee.Id,
                Street = "Hauptstr. 10", ZipCode = "86356", City = "Neusäß"
            },
            FamilyMembers = [new FamilyMemberInput { FirstName = "Jonas", LastName = "Weber", Email = "child@example.com",
                BirthDay = 14, BirthMonth = 11, BirthYear = 2012 }]
        };
        (await model.OnPostAsync()).Should().BeOfType<RedirectToPageResult>();
        (await db.Members.CountAsync()).Should().Be(2);
        model.TempData["Error"].Should().BeOfType<string>().Which.Should().Contain("parent@example.com").And.NotContain("child@example.com");
        account.Verify(x => x.SendInvitationEmailAsync("child@example.com", It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task Resend_EnforcesRolesAndExistingAccounts_AndReplacesPriorToken()
    {
        using var scope = _provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        var fee = TestDataBuilder.AdultFee();
        var member = TestDataBuilder.Member(email: "pending@example.com", fee: fee);
        db.Members.Add(member);
        await db.SaveChangesAsync();
        var invitations = scope.ServiceProvider.GetRequiredService<IInvitationService>();
        var first = await invitations.CreateInvitationAsync(member.Id, member.Email);
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<MembershipUser>>();
        var account = new Mock<IMemberAccountService>();
        DetailsModel Model(string role)
        {
            var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Test")) };
            return new DetailsModel(scope.ServiceProvider.GetRequiredService<IMemberService>(), invitations, account.Object,
                userManager, Config(), NullLogger<DetailsModel>.Instance)
            { PageContext = new PageContext { HttpContext = http }, TempData = new TempDataDictionary(http, Mock.Of<ITempDataProvider>()), Url = Mock.Of<IUrlHelper>() };
        }
        (await Model("Viewer").OnPostResendInvitationAsync(member.Id)).Should().BeOfType<ForbidResult>();
        (await Model("Editor").OnPostResendInvitationAsync(member.Id)).Should().BeOfType<RedirectToPageResult>();
        (await invitations.ValidateTokenAsync(first.Token)).Should().BeNull();
        account.Verify(x => x.SendInvitationEmailAsync(member.Email, It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        (await userManager.CreateAsync(new MembershipUser { UserName = member.Email, Email = member.Email }, "Password1!")).Succeeded.Should().BeTrue();
        var active = Model("Editor");
        await active.OnPostResendInvitationAsync(member.Id);
        active.TempData["Error"].Should().BeOfType<string>();
        account.Verify(x => x.SendInvitationEmailAsync(member.Email, It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoopbackSmtp_WithoutStartTls_FailsClosed_OrReportsAmbiguousData(bool dropAfterData)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var captured = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(timeout.Token);
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            using var writer = new StreamWriter(stream, Encoding.ASCII, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 localhost test");
            while (await reader.ReadLineAsync(timeout.Token) is { } line)
            {
                if (line.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase)) await writer.WriteLineAsync("250 localhost");
                else if (line.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase)) await writer.WriteLineAsync("250 ok");
                else if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("354 send data");
                    var data = new StringBuilder();
                    while (await reader.ReadLineAsync(timeout.Token) is { } body && body != ".") data.AppendLine(body);
                    captured.TrySetResult(data.ToString());
                    return; // connection closes without a DATA reply: delivery is unknown
                }
                else throw new InvalidOperationException("Unexpected command: " + line);
            }
        }, timeout.Token);
        try
        {
            var options = new MailOptions
            {
                DefaultFrom = new() { Email = "from@example.com" },
                Smtp = new() { Server = "127.0.0.1", Port = port, Timeout = 5,
                    Security = dropAfterData ? SmtpSecurityMode.None : SmtpSecurityMode.StartTls, AllowInsecure = dropAfterData }
            };
            var sender = new SmtpEmailSender(Options.Create(options), NullLogger<SmtpEmailSender>.Instance);
            var send = sender.SendAsync("to@example.com", "subject", "body");
            if (dropAfterData)
                (await captured.Task.WaitAsync(timeout.Token)).Should().Contain("Subject: subject");
            var act = async () => await send.WaitAsync(timeout.Token);
            await act.Should().ThrowAsync<Exception>();
            await server.WaitAsync(timeout.Token);
            if (!dropAfterData) captured.Task.IsCompleted.Should().BeFalse();
        }
        finally { timeout.Cancel(); listener.Stop(); }
    }
}
