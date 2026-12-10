using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using VereinMember.Data;
using VereinMember.Extensions;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.E2ETests;

public sealed class MembershipAdminBootstrapTests
{
    private const string Email = "first-admin@example.test";
    private const string Password = "InitialTest123";

    [Fact]
    public async Task ProvisioningCreatesOnlyTheFirstAdminAndLeavesClubDataEmpty()
    {
        await using var db = await BootstrapDatabase.CreateAsync();
        await db.RunAsync();
        await db.RunAsync("another-admin@example.test");

        await using var scope = db.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<MembershipUser>>();
        var admin = Assert.Single(await users.GetUsersInRoleAsync("Admin"));
        Assert.Equal(Email, admin.Email);
        Assert.True(await users.CheckPasswordAsync(admin, Password));
        Assert.Contains(await users.GetClaimsAsync(admin), c =>
            c.Type == MembershipAdminBootstrapper.MustChangePasswordClaimType && c.Value == "true");
        var context = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        Assert.Equal(1, await context.Users.CountAsync());
        Assert.Empty(await context.MembershipFees.ToListAsync());
        Assert.Empty(await context.Departments.ToListAsync());
    }

    [Theory]
    [InlineData(Email, "existing-user")]
    [InlineData("other@example.test", Email)]
    public async Task ProvisioningRejectsEmailOrUsernameCollisionWithoutPromotingTheAccount(
        string existingEmail, string existingName)
    {
        await using var db = await BootstrapDatabase.CreateAsync();
        const string existingPassword = "ExistingTest123";
        await using (var before = db.Services.CreateAsyncScope())
        {
            var users = before.ServiceProvider.GetRequiredService<UserManager<MembershipUser>>();
            Assert.True((await users.CreateAsync(new MembershipUser
            {
                Email = existingEmail,
                UserName = existingName
            }, existingPassword)).Succeeded);
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.RunAsync());
        Assert.Contains("unused email and username", error.Message);

        await using var after = db.Services.CreateAsyncScope();
        var manager = after.ServiceProvider.GetRequiredService<UserManager<MembershipUser>>();
        var existing = await manager.FindByNameAsync(existingName);
        Assert.NotNull(existing);
        Assert.False(await manager.IsInRoleAsync(existing, "Admin"));
        Assert.Empty(await manager.GetClaimsAsync(existing));
        Assert.True(await manager.CheckPasswordAsync(existing, existingPassword));
    }

    [Fact]
    public async Task ProvisioningRollsBackTheUserAndClaimIfAdminRoleAssignmentFails()
    {
        await using var db = await BootstrapDatabase.CreateAsync(new RejectUserRoleWrite());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.RunAsync());
        Assert.Equal("Injected role assignment failure", error.Message);

        await using var scope = db.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.UserClaims.ToListAsync());
        Assert.Empty(await context.Roles.ToListAsync());
    }

    private sealed class RejectUserRoleWrite : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<IdentityUserRole<string>>()
                .Any(entry => entry.State == EntityState.Added))
            {
                throw new InvalidOperationException("Injected role assignment failure");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class BootstrapDatabase(SqliteConnection connection, ServiceProvider services) : IAsyncDisposable
    {
        public ServiceProvider Services => services;

        public static async Task<BootstrapDatabase> CreateAsync(params IInterceptor[] interceptors)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Membership:Enabled"] = "true",
                ["ConnectionStrings:MembershipDb"] = "replaced by SQLite",
                ["MembershipEncryption:Key"] = Convert.ToBase64String(new byte[32]),
                ["MembershipMail:Mode"] = "Log"
            }).Build();
            var collection = new ServiceCollection().AddLogging().AddVereinMember(configuration);
            collection.AddDataProtection().UseEphemeralDataProtectionProvider();
            collection.RemoveAll<DbContextOptions<MembershipDbContext>>();
            collection.RemoveAll<DbContextOptions>();
            collection.RemoveAll<MembershipDbContext>();
            collection.RemoveAll<IDbContextOptionsConfiguration<MembershipDbContext>>();
            collection.AddDbContext<MembershipDbContext>(options => options.UseSqlite(connection)
                .AddInterceptors(interceptors));
            collection.AddScoped<MembershipDbContext>(provider =>
                new SqliteMembershipDbContext(provider.GetRequiredService<DbContextOptions<MembershipDbContext>>()));

            var services = collection.BuildServiceProvider();
            await using var scope = services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<MembershipDbContext>().Database.EnsureCreatedAsync();
            return new BootstrapDatabase(connection, services);
        }

        public Task RunAsync(string email = Email) => new MembershipAdminBootstrapper(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new MembershipBootstrapOptions { Enabled = true, Email = email, InitialPassword = Password }),
            services.GetRequiredService<ILogger<MembershipAdminBootstrapper>>()).StartAsync(default);

        public async ValueTask DisposeAsync()
        {
            await services.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
