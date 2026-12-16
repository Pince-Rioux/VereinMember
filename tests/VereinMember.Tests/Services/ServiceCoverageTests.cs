using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VereinMember.Data;
using VereinMember.Models;
using VereinMember.Tests.Fixtures;

namespace VereinMember.Services.Tests;

[Collection("StaticMembershipState")]
public sealed class ServiceCoverageTests
{
    [Fact]
    public async Task MemberCategoryRules_AdultMemberClearsCrossCategoryReferences()
    {
        await using var context = CreateContext();
        context.MembershipFees.Add(TestDataBuilder.AdultFee(id: 1));
        await context.SaveChangesAsync();

        var member = TestDataBuilder.Member(
            email: "adult@example.com",
            fee: await context.MembershipFees.SingleAsync());
        member.GuardianMemberId = 99;
        member.FamilyGroupId = 99;
        member.GuardianFirstName = "External";
        member.GuardianLastName = "Guardian";
        member.GuardianEmail = "guardian@example.com";
        member.GuardianPhone = "+491234";

        await MemberCategoryRules.ValidateAndNormalizeAsync(context, member);

        member.GuardianMemberId.Should().BeNull();
        member.FamilyGroupId.Should().BeNull();
        member.GuardianFirstName.Should().BeNull();
        member.GuardianLastName.Should().BeNull();
        member.GuardianEmail.Should().BeNull();
        member.GuardianPhone.Should().BeNull();
    }

    [Fact]
    public async Task MemberCategoryRules_YouthMemberAcceptsExternalGuardian()
    {
        await using var context = CreateContext();
        context.MembershipFees.Add(TestDataBuilder.YouthFee(id: 2));
        await context.SaveChangesAsync();

        var member = TestDataBuilder.Member(
            email: "youth@example.com",
            fee: await context.MembershipFees.SingleAsync(),
            birthDate: new DateTime(2012, 5, 10));
        member.GuardianFirstName = "Erika";
        member.GuardianLastName = "Beispiel";
        member.GuardianEmail = "erika@example.com";

        await MemberCategoryRules.ValidateAndNormalizeAsync(context, member);

        member.GuardianEmail.Should().Be("erika@example.com");
    }

    [Fact]
    public async Task MemberCategoryRules_YouthMemberRejectsSelfGuardian()
    {
        await using var context = CreateContext();
        context.MembershipFees.Add(TestDataBuilder.YouthFee(id: 2));
        await context.SaveChangesAsync();

        var member = TestDataBuilder.Member(
            id: 7,
            email: "youth@example.com",
            fee: await context.MembershipFees.SingleAsync(),
            birthDate: new DateTime(2012, 5, 10));
        member.GuardianMemberId = member.Id;

        var act = () => MemberCategoryRules.ValidateAndNormalizeAsync(context, member, member.Id);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("A member cannot be their own guardian.");
    }

    [Fact]
    public async Task MemberCategoryRules_MissingFeeThrows()
    {
        await using var context = CreateContext();
        var member = TestDataBuilder.Member(email: "missing@example.com");
        member.MembershipFeeId = 404;

        var act = () => MemberCategoryRules.ValidateAndNormalizeAsync(context, member);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Selected membership fee not found.");
    }

    [Fact]
    public async Task MemberCategoryRules_FamilyMemberClearsGuardianReferences()
    {
        await using var context = CreateContext();
        context.MembershipFees.Add(TestDataBuilder.FamilyFee(id: 3));
        context.FamilyGroups.Add(new FamilyGroup { Id = 10, Name = "Example Family" });
        await context.SaveChangesAsync();

        var member = TestDataBuilder.Member(
            email: "family@example.com",
            fee: await context.MembershipFees.SingleAsync());
        member.FamilyGroupId = 10;
        member.GuardianMemberId = 99;
        member.GuardianFirstName = "External";
        member.GuardianLastName = "Guardian";
        member.GuardianEmail = "guardian@example.com";

        await MemberCategoryRules.ValidateAndNormalizeAsync(context, member);

        member.GuardianMemberId.Should().BeNull();
        member.GuardianFirstName.Should().BeNull();
        member.GuardianLastName.Should().BeNull();
        member.GuardianEmail.Should().BeNull();
    }

    [Fact]
    public async Task PurgeService_DisabledOrWithoutExpiredMembers_ReturnsZero()
    {
        await using var provider = CreatePurgeProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();
        var logger = provider.GetRequiredService<ILogger<PurgeService>>();

        var disabled = new PurgeService(
            scopeFactory,
            logger,
            Options.Create(new PurgeOptions { Enabled = false }));
        (await disabled.PurgeExpiredRecordsAsync(CancellationToken.None)).Should().Be(0);

        var enabled = new PurgeService(
            scopeFactory,
            logger,
            Options.Create(new PurgeOptions { Enabled = true, RetentionYears = 3 }));
        (await enabled.PurgeExpiredRecordsAsync(CancellationToken.None)).Should().Be(0);
    }

    [Fact]
    public async Task PurgeService_InvalidRetentionOrExpiredMember_DryRunReturnsEligibleCount()
    {
        await using var provider = CreatePurgeProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        var fee = TestDataBuilder.AdultFee();
        context.MembershipFees.Add(fee);
        await context.SaveChangesAsync();
        context.Members.Add(TestDataBuilder.Member(
            email: "expired@example.com",
            fee: fee,
            status: MemberStatus.Former));
        await context.SaveChangesAsync();
        var expired = await context.Members.SingleAsync();
        expired.LeftAt = DateTime.UtcNow.AddYears(-5);
        await context.SaveChangesAsync();

        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();
        var logger = provider.GetRequiredService<ILogger<PurgeService>>();
        var invalid = new PurgeService(
            scopeFactory,
            logger,
            Options.Create(new PurgeOptions { Enabled = true, RetentionYears = 0 }));
        await FluentActions.Invoking(() => invalid.PurgeExpiredRecordsAsync(CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*at least 1*");

        var dryRun = new PurgeService(
            scopeFactory,
            logger,
            Options.Create(new PurgeOptions
            {
                Enabled = true,
                DryRun = true,
                RetentionYears = 3
            }));

        (await dryRun.PurgeExpiredRecordsAsync(CancellationToken.None)).Should().Be(1);
        (await context.Members.AsNoTracking().SingleAsync()).Email.Should().Be("expired@example.com");
    }

    [Fact]
    public void MembershipDisplay_UnknownEnumValuesUseEnumText()
    {
        MembershipDisplay.GetGermanStatus((MemberStatus)999).Should().Be("999");
        MembershipDisplay.GetGermanFeeCategory((FeeCategory)999).Should().Be("999");
    }

    private static MembershipDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MembershipDbContext>()
            .UseInMemoryDatabase($"ServiceCoverage_{Guid.NewGuid()}")
            .Options;
        return new MembershipDbContext(options);
    }

    private static ServiceProvider CreatePurgeProvider()
    {
        var databaseName = $"PurgeCoverage_{Guid.NewGuid()}";
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<MembershipDbContext>(o =>
            o.UseInMemoryDatabase(databaseName));
        services.AddScoped<IAuditService, AuditService>();
        return services.BuildServiceProvider();
    }
}
