using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VereinMember.Data;
using VereinMember.Models;

namespace VereinMember.Services;

/// <summary>
/// Creates the membership schema (if enabled) and the first Admin account.
/// Runs only when <see cref="MembershipBootstrapOptions.Enabled"/> is true and
/// no user is in the Admin role yet. The created account carries the
/// <see cref="MustChangePasswordClaimType"/> claim and must change its password.
/// </summary>
public sealed class MembershipAdminBootstrapper(
    IServiceScopeFactory scopeFactory,
    IOptions<MembershipBootstrapOptions> options,
    IHostEnvironment environment,
    ILogger<MembershipAdminBootstrapper> logger) : IHostedService
{
    public const string MustChangePasswordClaimType = "vm:must_change_password";

    private static readonly string[] Roles = ["Admin", "Member"];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var opts = options.Value;
        if (!opts.Enabled || !VereinMember.Extensions.ServiceCollectionExtensions.Enabled)
        {
            return;
        }
        if (!IsAllowedEnvironment(environment.EnvironmentName))
        {
            logger.LogWarning(
                "Membership bootstrap is disabled outside Development/Test environments. Current environment: {Environment}",
                environment.EnvironmentName);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<MembershipUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<MembershipUser>>();

        // Creates the database and applies pending migrations (test/development only).
        await context.Database.MigrateAsync(cancellationToken);

        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        if ((await userManager.GetUsersInRoleAsync("Admin")).Count > 0)
        {
            return; // already bootstrapped
        }

        var email = opts.Email.Trim();
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new MembershipUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };
            // Set the hash directly: the initial password intentionally bypasses the
            // complexity validator (it has no digit). The user must change it at first login.
            user.PasswordHash = hasher.HashPassword(user, opts.InitialPassword);
            var created = await userManager.CreateAsync(user);
            if (!created.Succeeded)
            {
                logger.LogError("Bootstrap admin could not be created: {Errors}",
                    string.Join("; ", created.Errors.Select(e => e.Code)));
                return;
            }
        }

        await userManager.AddToRoleAsync(user, "Admin");
        if (!await HasMustChangeClaimAsync(userManager, user))
        {
            await userManager.AddClaimAsync(user, new Claim(MustChangePasswordClaimType, "true"));
        }

        logger.LogWarning("Bootstrap admin {Email} created. Password change is required at first login.", email);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    internal static bool IsAllowedEnvironment(string environmentName) =>
        string.Equals(environmentName, Environments.Development, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(environmentName, "Test", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(environmentName, "Testing", StringComparison.OrdinalIgnoreCase);

    internal static async Task<bool> HasMustChangeClaimAsync(UserManager<MembershipUser> userManager, MembershipUser user)
    {
        var claims = await userManager.GetClaimsAsync(user);
        return claims.Any(c => c.Type == MustChangePasswordClaimType && c.Value == "true");
    }
}
