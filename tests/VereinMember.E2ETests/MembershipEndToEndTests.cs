using Microsoft.Playwright;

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

        await page.Locator("#Input_FirstName").FillAsync("Playwright");
        await page.Locator("#Input_LastName").FillAsync("Testmitglied");
        await page.Locator("#Input_Email").FillAsync(email);
        await page.Locator("#Input_BirthDay").SelectOptionAsync("15");
        await page.Locator("#Input_BirthMonth").SelectOptionAsync("6");
        await page.Locator("#Input_BirthYear").SelectOptionAsync("1990");
        await page.Locator("#Input_MembershipFeeId").SelectOptionAsync(host.AdultFeeId.ToString());
        await page.Locator("#Input_Street").FillAsync("Testweg 1");
        await page.Locator("#Input_ZipCode").FillAsync("12345");
        await page.Locator("#Input_City").FillAsync("Teststadt");
        await page.Locator("#Input_Country").FillAsync("Deutschland");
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

        await page.Locator("#Input_Phone").FillAsync("01234 567890");
        await page.Locator("#Input_City").FillAsync("Neue Teststadt");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("Profil erfolgreich aktualisiert.");
        Assert.Equal(host.BaseUrl + "/Membership/Profile", page.Url);
        Assert.Equal("Neue Teststadt", await page.Locator("#Input_City").InputValueAsync());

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
