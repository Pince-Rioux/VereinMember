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
/// Bootstraps default fee data and the first Admin account in an initialized membership database.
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

    private static readonly string[] Roles = ["Admin", "Member"];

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

        await SeedDefaultFeesIfEmptyAsync(context, cancellationToken);

        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var roleCreated = await roleManager.CreateAsync(new IdentityRole(role));
                if (!roleCreated.Succeeded)
                {
                    logger.LogError("Bootstrap role {Role} could not be created: {Errors}",
                        role,
                        string.Join("; ", roleCreated.Errors.Select(e => e.Code)));
                    return;
                }
            }
        }

        if ((await userManager.GetUsersInRoleAsync("Admin")).Count > 0)
        {
            logger.LogInformation("Membership Admin bootstrap skipped because an Admin account already exists.");
            return;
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
            var created = await userManager.CreateAsync(user, opts.InitialPassword);
            if (!created.Succeeded)
            {
                logger.LogError("Bootstrap admin could not be created: {Errors}",
                    string.Join("; ", created.Errors.Select(e => e.Code)));
                return;
            }
        }

        var roleAssigned = await userManager.AddToRoleAsync(user, "Admin");
        if (!roleAssigned.Succeeded)
        {
            logger.LogError("Bootstrap admin {Email} could not be assigned the Admin role: {Errors}",
                email,
                string.Join("; ", roleAssigned.Errors.Select(e => e.Code)));
            return;
        }
        if (!await HasMustChangeClaimAsync(userManager, user))
        {
            var claimAdded = await userManager.AddClaimAsync(user, new Claim(MustChangePasswordClaimType, "true"));
            if (!claimAdded.Succeeded)
            {
                logger.LogError("Bootstrap admin {Email} could not be flagged for a password change: {Errors}",
                    email,
                    string.Join("; ", claimAdded.Errors.Select(e => e.Code)));
                return;
            }
        }

        logger.LogWarning("Bootstrap admin {Email} created. Password change is required at first login.", email);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    internal static async Task SeedDefaultFeesIfEmptyAsync(
        MembershipDbContext context,
        CancellationToken cancellationToken = default)
    {
        if (await context.MembershipFees.AnyAsync(cancellationToken))
        {
            return;
        }

        context.MembershipFees.AddRange(
            new MembershipFee
            {
                Name = "Erwachsene",
                Amount = 80.00m,
                Interval = FeeInterval.Yearly,
                Category = FeeCategory.Adult,
                IsDefault = true
            },
            new MembershipFee
            {
                Name = "Jugend",
                Amount = 60.00m,
                Interval = FeeInterval.Yearly,
                Category = FeeCategory.Youth,
                IsDefault = true
            },
            new MembershipFee
            {
                Name = "Familie",
                Amount = 110.00m,
                Interval = FeeInterval.Yearly,
                Category = FeeCategory.Family,
                IsDefault = true
            });

        await context.SaveChangesAsync(cancellationToken);
    }

    internal static async Task<bool> HasMustChangeClaimAsync(UserManager<MembershipUser> userManager, MembershipUser user)
    {
        var claims = await userManager.GetClaimsAsync(user);
        return claims.Any(c => c.Type == MustChangePasswordClaimType && c.Value == "true");
    }
}
