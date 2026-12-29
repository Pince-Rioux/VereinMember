using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VereinMember.Models;
using VereinMember.Services;
using VereinMember.Tests.Fixtures;

namespace VereinMember.Tests.Services;

[Collection("StaticMembershipState")]
public sealed class ProfileVisibilityTests : IDisposable
{
    private readonly ServiceProvider _provider = TestDataBuilder.CreateServiceProvider("ProfileVisibility");

    [Fact]
    public void ProfileVisibilityOptions_UseEnumDisplayNames()
    {
        var options = MembershipFormHelper.LoadProfileVisibilityOptions();

        options.Select(option => (option.Value, option.Text)).Should().BeEquivalentTo(
        [
            (ProfileFieldVisibility.OnlyMe.ToString(), "Nur ich"),
            (ProfileFieldVisibility.Everyone.ToString(), "Alle"),
            (ProfileFieldVisibility.MyTeams.ToString(), "Meine Teams"),
            (ProfileFieldVisibility.Trainers.ToString(), "Trainer")
        ]);
    }

    [Fact]
    public void NewMember_ProfileFieldsDefaultToOnlyMe()
    {
        var member = new Member();

        member.EmailVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
        member.PhoneVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
        member.BirthDateVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
        member.StreetVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
        member.ZipCodeVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
        member.CityVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
        member.CountryVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
        member.NotesVisibility.Should().Be(ProfileFieldVisibility.OnlyMe);
    }

    [Fact]
    public void VisibilityAudience_RespectsOwnerTeamTrainerAndStaffRoles()
    {
        var viewer = new Member { Id = 1, Email = "viewer@example.com", DepartmentId = 10 };
        var sameTeam = new Member { Id = 2, Email = "same@example.com", DepartmentId = 10 };
        var otherTeam = new Member { Id = 3, Email = "other@example.com", DepartmentId = 11 };
        var ordinaryUser = CreateUser("viewer@example.com");
        var trainer = CreateUser("trainer@example.com", "Viewer");
        var admin = CreateUser("admin@example.com", "Admin");

        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.Everyone, otherTeam, viewer, ordinaryUser)
            .Should().BeTrue();
        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.MyTeams, sameTeam, viewer, ordinaryUser)
            .Should().BeTrue();
        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.MyTeams, otherTeam, viewer, ordinaryUser)
            .Should().BeFalse();
        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.Trainers, sameTeam, viewer, ordinaryUser)
            .Should().BeFalse();
        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.Trainers, sameTeam, viewer, trainer)
            .Should().BeTrue();
        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.OnlyMe, sameTeam, viewer, ordinaryUser)
            .Should().BeFalse();
        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.OnlyMe, viewer, viewer, ordinaryUser)
            .Should().BeTrue();
        MemberProfileVisibilityService.CanView(ProfileFieldVisibility.OnlyMe, otherTeam, viewer, admin)
            .Should().BeTrue();
    }

    [Fact]
    public async Task MemberSearch_OnlyMatchesFieldsVisibleToTheCurrentViewer()
    {
        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IMemberService>();
        var viewer = new Member
        {
            FirstName = "Trainer",
            LastName = "Viewer",
            Email = "trainer.viewer@example.com",
            DepartmentId = 10
        };
        var sameTeam = new Member
        {
            FirstName = "Team Visible",
            LastName = "Member",
            Email = "team.member@example.com",
            DepartmentId = 10,
            EmailVisibility = ProfileFieldVisibility.MyTeams
        };
        var trainerOnly = new Member
        {
            FirstName = "Trainer Visible",
            LastName = "Member",
            Email = "trainer.member@example.com",
            DepartmentId = 11,
            EmailVisibility = ProfileFieldVisibility.Trainers
        };
        var privateMember = new Member
        {
            FirstName = "Private",
            LastName = "Person",
            Email = "private.search@example.com"
        };
        context.Members.AddRange(viewer, sameTeam, trainerOnly, privateMember);
        await context.SaveChangesAsync();

        var (sameTeamResults, sameTeamCount) = await service.SearchVisibleAsync(
            "team.member@example.com", viewer.Email, viewer.DepartmentId, false, 1, 20);
        sameTeamCount.Should().Be(1);
        sameTeamResults.Select(member => member.Id).Should().Equal(sameTeam.Id);

        var (trainerResults, trainerCount) = await service.SearchVisibleAsync(
            "trainer.member@example.com", viewer.Email, viewer.DepartmentId, true, 1, 20);
        trainerCount.Should().Be(1);
        trainerResults.Select(member => member.Id).Should().Equal(trainerOnly.Id);

        var (nonTrainerResults, nonTrainerCount) = await service.SearchVisibleAsync(
            "trainer.member@example.com", viewer.Email, viewer.DepartmentId, false, 1, 20);
        nonTrainerCount.Should().Be(0);
        nonTrainerResults.Should().BeEmpty();

        var (privateResults, privateCount) = await service.SearchVisibleAsync(
            "private.search@example.com", viewer.Email, viewer.DepartmentId, false, 1, 20);
        privateCount.Should().Be(0);
        privateResults.Should().BeEmpty();
    }

    [Fact]
    public void Redaction_RemovesHiddenProfileAndAdministrativeFields()
    {
        var viewer = new Member { Id = 1, Email = "viewer@example.com", DepartmentId = 4 };
        var target = new Member
        {
            Id = 2,
            FirstName = "Visible",
            LastName = "Hidden",
            Email = "hidden@example.com",
            Phone = "555-0100",
            BankIban = "DE89370400440532013000",
            EmailVisibility = ProfileFieldVisibility.OnlyMe,
            PhoneVisibility = ProfileFieldVisibility.Trainers
        };

        MemberProfileVisibilityService.RedactForViewer(target, viewer, CreateUser("viewer@example.com"));

        target.FirstName.Should().Be("Visible");
        target.LastName.Should().Be("Hidden");
        target.Email.Should().BeEmpty();
        target.Phone.Should().BeNull();
        target.BankIban.Should().BeNull();
    }

    private static ClaimsPrincipal CreateUser(string email, string? role = null)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, email) };
        if (role != null)
            claims.Add(new Claim(ClaimTypes.Role, role));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    public void Dispose() => _provider.Dispose();
}
