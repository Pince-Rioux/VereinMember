using Microsoft.Playwright;

namespace VereinMember.E2ETests;

[Trait("Category", "E2E")]
public sealed class MembershipAdminPagesEndToEndTests(MembershipTestHost host) : IClassFixture<MembershipTestHost>
{
    [Fact]
    public async Task AdminCanManageMembersAndCreateAFamily()
    {
        const string adminEmail = "pages-admin@example.test";
        const string initialPassword = "InitialPages123";
        const string newPassword = "ChangedPages123";
        var memberEmail = $"admin-created-{Guid.NewGuid():N}@example.test";
        await host.ProvisionAdminAsync(adminEmail, initialPassword);

        await using var page = await host.NewPageAsync();
        await page.GotoAsync("/Membership/Login");
        await page.Locator("#Input_Email").FillAsync(adminEmail);
        await page.Locator("#Input_Password").FillAsync(initialPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/ChangePassword");

        await page.Locator("#Input_CurrentPassword").FillAsync(initialPassword);
        await page.Locator("#Input_NewPassword").FillAsync(newPassword);
        await page.Locator("#Input_ConfirmPassword").FillAsync(newPassword);
        await page.GetByRole(AriaRole.Button, new() { Name = "Passwort speichern", Exact = true }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(host.BaseUrl + "/Membership/Admin");

        await page.GotoAsync("/Membership/Members");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Mitglieder", Exact = true }))
            .ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Neues Mitglied" }).ClickAsync();

        await page.Locator("#Input_FirstName").FillAsync("Admin");
        await page.Locator("#Input_LastName").FillAsync("Testmitglied");
        await page.Locator("#Input_Email").FillAsync(memberEmail);
        await page.Locator("#Input_BirthDay").SelectOptionAsync("15");
        await page.Locator("#Input_BirthMonth").SelectOptionAsync("6");
        await page.Locator("#Input_BirthYear").SelectOptionAsync("1990");
        await page.Locator("#Input_MembershipFeeId").SelectOptionAsync(host.AdultFeeId.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Anlegen", Exact = true }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Mitglied-Details", Exact = true }))
            .ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync(memberEmail);

        page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Einladung erneut senden" }).ClickAsync();
        await Assertions.Expect(page.Locator(".alert-success"))
            .ToContainTextAsync("Die neue Einladung wurde");

        var download = await page.RunAndWaitForDownloadAsync(() =>
            page.GetByRole(AriaRole.Button, new() { Name = "Datenexport (JSON)" }).ClickAsync());
        Assert.StartsWith("mitglied-", download.SuggestedFilename);
        Assert.EndsWith("-export.json", download.SuggestedFilename);

        await page.GetByRole(AriaRole.Link, new() { Name = "Bearbeiten" }).ClickAsync();
        await page.Locator("#Input_Phone").FillAsync("+49 1234 567890");
        await page.GetByRole(AriaRole.Button, new() { Name = "Speichern", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".alert-success"))
            .ToContainTextAsync("erfolgreich aktualisiert");

        var memberRow = page.GetByRole(AriaRole.Row).Filter(new() { HasText = memberEmail });
        await memberRow.GetByRole(AriaRole.Link, new() { Name = "Details" }).ClickAsync();
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("+49 1234 567890");
        await page.GetByRole(AriaRole.Link, new() { Name = "Zurück zur Liste" }).ClickAsync();

        memberRow = page.GetByRole(AriaRole.Row).Filter(new() { HasText = memberEmail });
        await memberRow.GetByRole(AriaRole.Link, new() { Name = "Löschen" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Löschen", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".alert-success"))
            .ToContainTextAsync("wurde deaktiviert");

        await page.GetByRole(AriaRole.Link, new() { Name = "Neues Mitglied" }).ClickAsync();
        await page.Locator("#Input_FirstName").FillAsync("Familie");
        await page.Locator("#Input_LastName").FillAsync("Hauptmitglied");
        await page.Locator("#Input_Email").FillAsync($"family-admin-{Guid.NewGuid():N}@example.test");
        await page.Locator("#Input_BirthDay").SelectOptionAsync("15");
        await page.Locator("#Input_BirthMonth").SelectOptionAsync("6");
        await page.Locator("#Input_BirthYear").SelectOptionAsync("1985");
        await page.Locator("#Input_MembershipFeeId").SelectOptionAsync(host.FamilyFeeId.ToString());
        await Assertions.Expect(page.Locator("#familySection")).ToBeVisibleAsync();
        await page.Locator("#addFamilyMemberBtn").ClickAsync();

        await page.Locator("input[name='FamilyMembers[0].FirstName']").FillAsync("Familie");
        await page.Locator("input[name='FamilyMembers[0].LastName']").FillAsync("Kind");
        await page.Locator("input[name='FamilyMembers[0].Email']").FillAsync($"family-child-{Guid.NewGuid():N}@example.test");
        await page.Locator("select[name='FamilyMembers[0].BirthDay']").SelectOptionAsync("15");
        await page.Locator("select[name='FamilyMembers[0].BirthMonth']").SelectOptionAsync("6");
        await page.Locator("select[name='FamilyMembers[0].BirthYear']").SelectOptionAsync("2010");
        await page.GetByRole(AriaRole.Button, new() { Name = "Anlegen", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".alert-success"))
            .ToContainTextAsync("2 Familienmitglieder angelegt");
    }
}
