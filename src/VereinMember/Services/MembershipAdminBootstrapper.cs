using System.Data;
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
/// Provisions the first Admin account in a migrated membership database.
/// Runs only when <see cref="MembershipBootstrapOptions.Enabled"/> is true and
/// no user is in the Admin role yet. The created account carries the
/// <see cref="MustChangePasswordClaimType"/> claim and must change its password.
/// </summary>
public sealed class MembershipAdminBootstrapper(
    IServiceScopeFactory scopeFactory,
    IOptions<MembershipBootstrapOptions> options,
    ILogger<MembershipAdminBootstrapper> logger) : IHostedService
{
    public const string MustChangePasswordClaimType = "vm:must_change_password";

    private const string AdminRole = "Admin";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var opts = options.Value;
        if (!opts.Enabled)
        {
            logger.LogInformation("Membership Admin bootstrap is disabled by configuration.");
            return;
        }

        if (!VereinMember.Extensions.ServiceCollectionExtensions.Enabled)
        {
            logger.LogInformation("Membership Admin bootstrap skipped because membership is disabled.");
            return;
        }

        opts.Validate();

        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<MembershipUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await context.Database.CanConnectAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "The membership database is unavailable. Create it and apply EF Core migrations before enabling Admin bootstrap.");
        }

        var pendingMigrations = await context.Database.GetPendingMigrationsAsync(cancellationToken);
        if (pendingMigrations.Any())
        {
            throw new InvalidOperationException(
                $"The membership database has pending EF Core migrations ({string.Join(", ", pendingMigrations)}). Apply migrations before enabling Admin bootstrap.");
        }

        if (await ProvisionAdminAsync(context, userManager, roleManager, opts, cancellationToken))
        {
            logger.LogInformation("First membership Admin created. Disable bootstrap and remove the initial password from configuration.");
        }
        else
        {
            logger.LogInformation("Membership Admin bootstrap skipped because an Admin account already exists.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task<bool> ProvisionAdminAsync(
        MembershipDbContext context,
        UserManager<MembershipUser> userManager,
        RoleManager<IdentityRole> roleManager,
        MembershipBootstrapOptions options,
        CancellationToken cancellationToken = default)
    {
        // All Identity stores above share this scoped DbContext. Commit only once the
        // new user has both the password-change claim and the Admin role.
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var roleExists = await roleManager.RoleExistsAsync(AdminRole);
        if (roleExists && (await userManager.GetUsersInRoleAsync(AdminRole)).Count > 0)
        {
            return false;
        }

        var email = options.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null ||
            await userManager.FindByNameAsync(email) is not null)
        {
            throw new InvalidOperationException(
                "Membership Admin bootstrap requires an unused email and username. No existing account was changed.");
        }

        if (!roleExists)
        {
            EnsureSuccess(await roleManager.CreateAsync(new IdentityRole(AdminRole)), "create the Admin role");
        }

        var user = new MembershipUser { UserName = email, Email = email, EmailConfirmed = true };
        EnsureSuccess(await userManager.CreateAsync(user, options.InitialPassword), "create the first Admin account");
        EnsureSuccess(await userManager.AddClaimAsync(user, new Claim(MustChangePasswordClaimType, "true")),
            "require a password change");
        EnsureSuccess(await userManager.AddToRoleAsync(user, AdminRole), "assign the Admin role");

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static void EnsureSuccess(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Membership Admin bootstrap could not {operation}: " +
                string.Join(", ", result.Errors.Select(error => error.Code)));
        }
    }

    internal static async Task<bool> HasMustChangeClaimAsync(UserManager<MembershipUser> userManager, MembershipUser user)
    {
        var claims = await userManager.GetClaimsAsync(user);
        return claims.Any(c => c.Type == MustChangePasswordClaimType && c.Value == "true");
    }
}
