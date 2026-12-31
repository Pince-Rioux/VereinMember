using Microsoft.Playwright;
using ZXing;
using ZXing.Common;

namespace VereinMember.E2ETests;

[Trait("Category", "E2E")]
public sealed class MembershipEndToEndTests(MembershipTestHost host) : IClassFixture<MembershipTestHost>
{
    [Fact]
    public async Task MembershipPages_UseTheLibraryLayoutAndStylesByDefault()
    {
        await using var page = await host.NewPageAsync();

        var response = await page.GotoAsync("/Membership/Login");
        Assert.NotNull(response);
        Assert.True(response.Ok, $"Expected the login page, got HTTP {response.Status}.");
        Assert.Contains("/_content/VereinMember/css/membership.css",
            await page.Locator("head").InnerHTMLAsync());

        response = await page.GotoAsync("/_content/VereinMember/css/membership.css");
        Assert.NotNull(response);
        Assert.True(response.Ok, $"Expected the RCL stylesheet, got HTTP {response.Status}.");
        Assert.Contains(".membership-header", await page.Locator("body").InnerTextAsync());
    }

    [Fact]
    public async Task CardQrFromProfile_ValidatesInOfflineVerifier()
    {
        var email = $"card-{Guid.NewGuid():N}@example.test";
        const string password = "TestPassword123";
        await host.CreateMemberAccountAsync(email, password);
        await using var page = await host.NewPageAsync();
        page.SetDefaultTimeout(30_000);
        await page.GotoAsync("/Membership/Login");
        await page.Locator("#Input_Email").FillAsync(email);
        await page.Locator("#Input_Password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Profile", new() { Timeout = 30_000 });
        await Assertions.Expect(page.Locator(".membership-card")).Not.ToContainTextAsync("QR Code Text");
        string? decodedText = null;
        var svgViewBox = await page.Locator(".membership-card-qr svg").GetAttributeAsync("viewBox");
        Assert.False(string.IsNullOrWhiteSpace(svgViewBox));
        // Decode the actual browser-rendered QR, including its centre label and CSS scaling,
        // on desktop, mobile and in the print layout.
        foreach (var layout in new[] { "desktop", "mobile", "print" })
        {
            await page.SetViewportSizeAsync(layout == "mobile" ? 375 : 1280, 900);
            await page.EmulateMediaAsync(new() { Media = layout == "print" ? Media.Print : Media.Screen });
            var screenshot = await page.Locator(".membership-card-qr").ScreenshotAsync();
            var qrPixels = await page.EvaluateAsync<QrPixelData>(@"async png => {
            const image = new Image();
            image.src = 'data:image/png;base64,' + png;
            await image.decode();
            const canvas = document.createElement('canvas');
            canvas.width = image.naturalWidth;
            canvas.height = image.naturalHeight;
            const context = canvas.getContext('2d');
            context.drawImage(image, 0, 0);
            return { width: canvas.width, height: canvas.height,
                rgba: Array.from(context.getImageData(0, 0, canvas.width, canvas.height).data) };
        }", Convert.ToBase64String(screenshot));
            var reader = new BarcodeReaderGeneric { Options = new DecodingOptions { TryHarder = true } };
            var decoded = reader.Decode(qrPixels.Rgba, qrPixels.Width, qrPixels.Height, RGBLuminanceSource.BitmapFormat.RGBA32);
            Assert.True(decoded != null, $"Could not decode the rendered QR in {layout} layout ({qrPixels.Width}x{qrPixels.Height}).");
            Assert.StartsWith("VCN1.", decoded!.Text);
            if (decodedText is null)
                decodedText = decoded.Text;
            else
                Assert.Equal(decodedText, decoded.Text);
        }
        var verifierPath = Path.Combine(Path.GetTempPath(), $"card-verifier-{Guid.NewGuid():N}.html");
        try
        {
            await File.WriteAllTextAsync(verifierPath, await host.CreateOfflineVerifierHtmlAsync());
            await using var verifierPage = await host.NewPageAsync();
            verifierPage.SetDefaultTimeout(30_000);
            await verifierPage.GotoAsync(new Uri(verifierPath).AbsoluteUri);
            Assert.NotNull(decodedText);
            await verifierPage.Locator("#token").FillAsync(decodedText);
            await verifierPage.GetByRole(AriaRole.Button, new() { Name = "Verify card" }).ClickAsync();
            await Assertions.Expect(verifierPage.Locator("#result"))
                .ToContainTextAsync("VALID - Test Mitglied", new() { Timeout = 30_000 });
        }
        finally
        {
            File.Delete(verifierPath);
        }
    }

    private sealed class QrPixelData
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public byte[] Rgba { get; set; } = [];
    }

    [Fact]
    public async Task Profile_RequiresAuthentication()
    {
        await using var page = await host.NewPageAsync();

        var response = await page.GotoAsync("/Membership/Profile");

        Assert.NotNull(response);
        Assert.True(response.Ok, $"Expected the login page, got HTTP {response.Status}.");
        Assert.Equal(host.BaseUrl + "/Membership/Login?ReturnUrl=%2FMembership%2FProfile", page.Url);
        Assert.Equal("Anmelden", await page.Locator("h1").InnerTextAsync());
    }

    [Fact]
    public async Task PasswordReset_SendsSingleUseLinkAndResetsExistingAccount()
    {
        var email = $"reset-{Guid.NewGuid():N}@example.test";
        const string oldPassword = "OldPassword123";
        const string newPassword = "NewPassword456";
        await host.CreateMemberAccountAsync(email, oldPassword);

        await using var page = await host.NewPageAsync();
        await page.GotoAsync("/Membership/Login");
        await page.GetByRole(AriaRole.Link, new() { Name = "Passwort vergessen?" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/ForgotPassword");
        await page.Locator("#Input_Email").FillAsync(email);
        await page.GetByRole(AriaRole.Button, new() { Name = "Link anfordern" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status))
            .ToContainTextAsync("Wenn für diese E-Mail-Adresse ein Konto besteht");

        var resetLink = await host.WaitForPasswordResetLinkAsync(email);
        var response = await page.GotoAsync(resetLink);
        Assert.NotNull(response);
        Assert.Contains("no-store", response.Headers["cache-control"]);
        Assert.Equal("no-referrer", response.Headers["referrer-policy"]);

        await page.Locator("#Input_Password").FillAsync(newPassword);
        await page.Locator("#Input_ConfirmPassword").FillAsync("MismatchPassword123");
        await page.GetByRole(AriaRole.Button, new() { Name = "Passwort speichern" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert))
            .ToContainTextAsync("Die Passwörter stimmen nicht überein");

        await page.Locator("#Input_Password").FillAsync(newPassword);
        await page.Locator("#Input_ConfirmPassword").FillAsync(newPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passwort speichern" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Login");
        await Assertions.Expect(page.GetByRole(AriaRole.Status))
            .ToContainTextAsync("Ihr Passwort wurde zurückgesetzt");

        await page.Locator("#Input_Email").FillAsync(email);
        await page.Locator("#Input_Password").FillAsync(newPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Profile");
        Assert.Equal(0, await page.Locator("#Input_FirstNameVisibility, #Input_LastNameVisibility").CountAsync());
        await Assertions.Expect(page.Locator("#Input_EmailVisibility")).ToHaveValueAsync("OnlyMe");
        await Assertions.Expect(page.Locator("#Input_PhoneVisibility")).ToHaveValueAsync("OnlyMe");

        await page.GotoAsync(resetLink);
        await page.Locator("#Input_Password").FillAsync("AnotherPassword789");
        await page.Locator("#Input_ConfirmPassword").FillAsync("AnotherPassword789");
        await page.GetByRole(AriaRole.Button, new() { Name = "Passwort speichern" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert))
            .ToContainTextAsync("ungültig oder abgelaufen");
    }

    [Fact]
    public async Task PasswordResetRequest_DoesNotDiscloseUnknownAccounts()
    {
        var emailsBefore = Directory.Exists(host.MailDirectory)
            ? Directory.GetFiles(host.MailDirectory, "*.eml").Length
            : 0;
        await using var page = await host.NewPageAsync();
        await page.GotoAsync("/Membership/ForgotPassword");
        await page.Locator("#Input_Email").FillAsync($"unknown-{Guid.NewGuid():N}@example.test");
        await page.GetByRole(AriaRole.Button, new() { Name = "Link anfordern" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status))
            .ToContainTextAsync("Wenn für diese E-Mail-Adresse ein Konto besteht");
        var emailsAfter = Directory.Exists(host.MailDirectory)
            ? Directory.GetFiles(host.MailDirectory, "*.eml").Length
            : 0;
        Assert.Equal(emailsBefore, emailsAfter);
    }

    [Fact]
    public async Task FamilyMember_CanAddAnotherMemberAndSendAnInvitation()
    {
        var email = $"family-{Guid.NewGuid():N}@example.test";
        var newMemberEmail = $"family-add-{Guid.NewGuid():N}@example.test";
        const string password = "FamilyPassword123";
        await host.CreateFamilyMemberAccountAsync(email, password);

        await using var page = await host.NewPageAsync();
        await page.GotoAsync("/Membership/Login");
        await page.Locator("#Input_Email").FillAsync(email);
        await page.Locator("#Input_Password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Profile");

        await page.Locator("#NewFamilyMember_FirstName").FillAsync("Alex");
        await page.Locator("#NewFamilyMember_LastName").FillAsync("Mitglied");
        await page.Locator("#NewFamilyMember_Email").FillAsync(newMemberEmail);
        await page.Locator("select[name='NewFamilyMember.BirthDay']").SelectOptionAsync("15");
        await page.Locator("select[name='NewFamilyMember.BirthMonth']").SelectOptionAsync("6");
        await page.Locator("select[name='NewFamilyMember.BirthYear']").SelectOptionAsync("2010");
        var formAction = await page.Locator("form[method='post']").Nth(1).GetAttributeAsync("action");
        Assert.Contains("handler=AddFamilyMember", formAction);
        var response = await page.RunAndWaitForResponseAsync(
            () => page.GetByRole(AriaRole.Button, new() { Name = "Familienmitglied hinzufügen" }).ClickAsync(),
            result => result.Request.Method == "POST");
        Assert.True(response.Status is 302 or 303,
            $"Expected the profile handler to redirect, got HTTP {response.Status}: " +
            await page.Locator("main").InnerTextAsync());

        await Assertions.Expect(page.Locator(".alert-success"))
            .ToContainTextAsync("Familienmitglied wurde hinzugefügt");
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("Alex Mitglied");
        await host.WaitForInvitationLinkAsync(newMemberEmail);
    }

    [Fact]
    public async Task FirstAdminMustChangePasswordBeforeUsingMembership()
    {
        const string email = "browser-admin@example.test";
        const string initialPassword = "InitialBrowser123";
        const string newPassword = "NewBrowser123";
        await host.ProvisionAdminAsync(email, initialPassword);
        await using var page = await host.NewPageAsync();

        await LoginAsync(page, initialPassword);
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/ChangePassword");
        await page.GotoAsync("/Membership/Profile");
        Assert.Equal(host.BaseUrl + "/Membership/ChangePassword", page.Url);
        await page.GotoAsync("/HostAdmin");
        Assert.Contains("/Membership/AccessDenied", page.Url);
        await page.GotoAsync("/Membership/ChangePassword");

        await using var stalePage = await host.NewPageAsync();
        await LoginAsync(stalePage, initialPassword, "?returnUrl=%2FHostAdmin");
        await Assertions.Expect(stalePage).ToHaveURLAsync(host.BaseUrl + "/Membership/ChangePassword");

        await page.Locator("#Input_CurrentPassword").FillAsync(initialPassword);
        await page.Locator("#Input_NewPassword").FillAsync(newPassword);
        await page.Locator("#Input_ConfirmPassword").FillAsync(newPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passwort speichern", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Admin");
        await page.GetByRole(AriaRole.Link, new() { Name = "Mitgliedsausweise prüfen" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/CardVerifier");
        var verifierDownload = await page.RunAndWaitForDownloadAsync(
            () => page.GetByRole(AriaRole.Link, new() { Name = "Offline-Prüfer herunterladen" }).ClickAsync());
        Assert.Equal("vcn-card-verifier.html", verifierDownload.SuggestedFilename);
        var verifierPath = await verifierDownload.PathAsync();
        Assert.NotNull(verifierPath);
        Assert.Contains("crypto.subtle.verify", await File.ReadAllTextAsync(verifierPath));
        var savedVerifierPath = Path.Combine(
            Path.GetTempPath(),
            $"vcn-card-verifier-{Guid.NewGuid():N}.html");
        try
        {
            await verifierDownload.SaveAsAsync(savedVerifierPath);
            await page.GotoAsync(new Uri(savedVerifierPath).AbsoluteUri);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "VCN Membership Card Verifier" }))
                .ToBeVisibleAsync();
            await page.Locator("#token").FillAsync(await host.CreateCardTokenAsync());
            await page.GetByRole(AriaRole.Button, new() { Name = "Verify card" }).ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("VALID - Offline Testmitglied");

            var tamperedParts = (await page.Locator("#token").InputValueAsync()).Split('.');
            tamperedParts[2] = (tamperedParts[2][0] == 'A' ? 'B' : 'A') + tamperedParts[2][1..];
            await page.Locator("#token").FillAsync(string.Join('.', tamperedParts));
            await page.GetByRole(AriaRole.Button, new() { Name = "Verify card" }).ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("Signature invalid");

            await page.Locator("#token").FillAsync(
                await host.CreateCardTokenAsync(DateTimeOffset.UtcNow.AddYears(-2)));
            await page.GetByRole(AriaRole.Button, new() { Name = "Verify card" }).ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("Card expired after");
        }
        finally
        {
            File.Delete(savedVerifierPath);
        }
        await page.GotoAsync("/Membership/Admin");
        Assert.True((await page.GotoAsync("/HostAdmin"))!.Ok);
        await stalePage.GotoAsync("/HostAdmin");
        Assert.Contains("/Membership/AccessDenied", stalePage.Url);
        await stalePage.GotoAsync("/Membership/ChangePassword");
        Assert.Equal(host.BaseUrl + "/Membership/Login", stalePage.Url);

        await using var freshPage = await host.NewPageAsync();
        await LoginAsync(freshPage, initialPassword);
        await freshPage.Locator(".alert-danger").WaitForAsync();
        await LoginAsync(freshPage, newPassword);
        await Assertions.Expect(freshPage).ToHaveURLAsync(host.BaseUrl + "/Membership/Admin");

        static async Task LoginAsync(IPage browserPage, string password, string query = "")
        {
            await browserPage.GotoAsync("/Membership/Login" + query);
            await browserPage.Locator("#Input_Email").FillAsync(email);
            await browserPage.Locator("#Input_Password").FillAsync(password);
            await browserPage.GetByRole(AriaRole.Button, new() { Name = "Anmelden", Exact = true }).ClickAsync();
        }
    }

    [Fact]
    public async Task Registration_Activation_Login_ProfileUpdate_And_Logout()
    {
        await using var page = await host.NewPageAsync();
        var email = $"member-{Guid.NewGuid():N}@example.test";
        const string password = "TestPassword123";

        var response = await page.GotoAsync("/Membership/Register");
        Assert.NotNull(response);
        Assert.True(response.Ok, $"Expected the registration page, got HTTP {response.Status}.");
        Assert.Equal(0, await page.Locator("table").CountAsync());
        Assert.True(await page.Locator("#Input_EmailVisibility")
            .EvaluateAsync<bool>("select => select.parentElement?.querySelector('#Input_Email') !== null"));
        Assert.True(await page.Locator("#Input_StreetVisibility")
            .EvaluateAsync<bool>("select => select.parentElement?.querySelector('#Input_Street') !== null"));

        await page.Locator("#Input_FirstName").FillAsync("Playwright");
        await page.Locator("#Input_LastName").FillAsync("Testmitglied");
        await page.Locator("#Input_Email").FillAsync(email);
        await Assertions.Expect(page.Locator("#Input_EmailVisibility")).ToHaveValueAsync("OnlyMe");
        await Assertions.Expect(page.Locator("#Input_PhoneVisibility")).ToHaveValueAsync("OnlyMe");
        await page.Locator("#Input_EmailVisibility").SelectOptionAsync("Trainers");
        await page.Locator("#Input_PhoneVisibility").SelectOptionAsync("Everyone");
        await page.Locator("#Input_BirthDay").SelectOptionAsync("15");
        await page.Locator("#Input_BirthMonth").SelectOptionAsync("6");
        await page.Locator("#Input_BirthYear").SelectOptionAsync("1990");
        await page.Locator("#Input_BirthDateVisibility").SelectOptionAsync("MyTeams");
        await page.Locator("#Input_MembershipFeeId").SelectOptionAsync(host.AdultFeeId.ToString());
        await page.Locator("#Input_Street").FillAsync("Testweg 1");
        await page.Locator("#Input_ZipCode").FillAsync("12345");
        await page.Locator("#Input_City").FillAsync("Teststadt");
        await page.Locator("#Input_Country").FillAsync("Deutschland");
        await page.Locator("#Input_StreetVisibility").SelectOptionAsync("Everyone");
        // IBAN from the public ISO 13616 example, used only as synthetic test data.
        await page.Locator("#Input_BankIban").FillAsync("DE89 3704 0044 0532 0130 00");
        await page.Locator("#Input_PrivacyConsented").CheckAsync();
        await page.Locator("#Input_SepaMandateConsented").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Registrieren", Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Membership/RegisterConfirmation(?:\\?.*)?$"));
        Assert.Contains(email, await page.Locator("main").InnerTextAsync());

        var invitationLink = await host.WaitForInvitationLinkAsync(email);
        response = await page.GotoAsync(invitationLink);
        Assert.NotNull(response);
        Assert.True(response.Ok, $"Expected the activation page, got HTTP {response.Status}.");
        Assert.Contains("Registrierung abschließen", await page.Locator("h1").InnerTextAsync());
        await page.Locator("#Input_Password").FillAsync(password);
        await page.Locator("#Input_ConfirmPassword").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Registrierung abschließen", Exact = true }).ClickAsync();
        await page.Locator(".success-message").WaitForAsync();

        await page.GotoAsync("/Membership/Login");
        await page.Locator("#Input_Email").FillAsync(email);
        await page.Locator("#Input_Password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Profile", new() { Timeout = 15_000 });
        Assert.Equal(0, await page.Locator("table").CountAsync());
        Assert.Equal(0, await page.Locator("#Input_FirstNameVisibility, #Input_LastNameVisibility").CountAsync());
        Assert.True(await page.Locator("#Input_PhoneVisibility")
            .EvaluateAsync<bool>("select => select.parentElement?.querySelector('#Input_Phone') !== null"));
        await Assertions.Expect(page.Locator("#Input_EmailVisibility")).ToHaveValueAsync("Trainers");
        await Assertions.Expect(page.Locator("#Input_PhoneVisibility")).ToHaveValueAsync("Everyone");
        await Assertions.Expect(page.Locator("#Input_BirthDateVisibility")).ToHaveValueAsync("MyTeams");
        await Assertions.Expect(page.Locator("#Input_StreetVisibility")).ToHaveValueAsync("Everyone");
        await Assertions.Expect(page.Locator(".membership-card")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".membership-card")).ToContainTextAsync("VCN");
        await Assertions.Expect(page.Locator(".membership-card-qr svg")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".membership-card")).Not.ToContainTextAsync("QR Code Text");
        await Assertions.Expect(page.Locator(".membership-card-qr-mark"))
            .ToHaveCSSAsync("white-space", "pre-line");
        await Assertions.Expect(page.Locator(".membership-card-qr-mark"))
            .ToHaveCSSAsync("text-align", "center");

        await page.Locator("#Input_Phone").FillAsync("01234 567890");
        await page.Locator("#Input_City").FillAsync("Neue Teststadt");
        await page.Locator("#Input_BankIban").FillAsync("GB82 WEST 1234 5698 7654 32");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("Profil erfolgreich aktualisiert.");
        Assert.Equal(host.BaseUrl + "/Membership/Profile", page.Url);
        Assert.Equal("Neue Teststadt", await page.Locator("#Input_City").InputValueAsync());
        Assert.Equal("GB82 WEST 1234 5698 7654 32", await page.Locator("#Input_BankIban").InputValueAsync());

        await page.Locator("form").GetByRole(AriaRole.Link, new() { Name = "Abmelden", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Anmelden", Exact = true }))
            .ToBeVisibleAsync(new() { Timeout = 15_000 });
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Login");
        await page.GotoAsync("/Membership/Profile", new() { WaitUntil = WaitUntilState.Commit });
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Login?ReturnUrl=%2FMembership%2FProfile");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Anmelden", Exact = true }))
            .ToBeVisibleAsync(new() { Timeout = 15_000 });
    }
}
