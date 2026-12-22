using VereinMember.Data;
using VereinMember.Models;
using VereinMember.Services;
using VereinMail;
using Microsoft.AspNetCore.Identity;
using VereinMember.Services.Validators;
using VereinMember.Services.Encryption;
using VereinMember.Data.EntityConfigurations;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;
using VereinMember.Configuration;

namespace VereinMember.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Indicates whether membership pages are enabled for the current host.
    /// Checked by RequireMembershipEnabledAttribute.
    /// </summary>
    public static bool Enabled = true;
    public static IServiceCollection AddVereinMember(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Validate required configuration first before mutating static module state
        var enabled = configuration.GetValue<bool?>("Membership:Enabled")
                      ?? configuration.GetValue<bool>("ClubMembership:Enabled");
        var connStr = configuration.GetConnectionString("MembershipDb")
                      ?? configuration.GetConnectionString("ClubMembershipDb")
                      ?? configuration.GetConnectionString("VolleyballClub")
                      ?? throw new InvalidOperationException("No valid connection string found. Configure 'MembershipDb'.");

        // Add AES-256-GCM encryption for sensitive personal data (fail closed if key is missing)
        var key = configuration["MembershipEncryption:Key"];
        if (string.IsNullOrWhiteSpace(key))
            key = Environment.GetEnvironmentVariable("MEMBERSHIP_ENCRYPTION_KEY");

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException(
                "MembershipEncryption:Key configuration or MEMBERSHIP_ENCRYPTION_KEY environment variable must be set to a valid base64-encoded 256-bit (32-byte) key.");
        }

        var encryptionService = new AesEncryptionService(key);

        var mailMode = configuration.GetValue<string>("MembershipMail:Mode")?.Trim().ToLowerInvariant();
        if (mailMode is not ("file" or "smtp" or "log"))
        {
            throw new InvalidOperationException("MembershipMail:Mode must be explicitly set to File, Smtp, or Log.");
        }

        if (mailMode == "smtp")
        {
            var options = configuration.GetSection("MembershipMail").Get<MailOptions>() ?? new MailOptions();
            if (string.IsNullOrWhiteSpace(options.Smtp.Server))
                throw new InvalidOperationException("MembershipMail:Smtp:Server must be configured when MembershipMail:Mode is 'Smtp'.");
            if (options.Smtp.AllowInsecure || !options.Smtp.VerifyServerCertificate ||
                options.Smtp.Security is not (SmtpSecurityMode.StartTls or SmtpSecurityMode.SslOnConnect))
                throw new InvalidOperationException("MembershipMail SMTP requires verified TLS (StartTls or SslOnConnect) and AllowInsecure=false.");
        }

        Enabled = enabled;

        // Register the Membership DbContext (now includes Identity tables in Membership schema)
        services.AddDbContext<MembershipDbContext>(options =>
            options.UseSqlServer(connStr));
        services.Configure<MembershipUiOptions>(configuration.GetSection(MembershipUiOptions.SectionName));
        services.Configure<MembershipCardOptions>(configuration.GetSection(MembershipCardOptions.SectionName));

        // Register Identity for the library-owned membership accounts.
        services.AddIdentityCore<MembershipUser>(options =>
            {
                // Password requirements for member accounts
                options.Password.RequireDigit = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;

                // Lockout settings
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<MembershipDbContext>()
            .AddClaimsPrincipalFactory<MembershipClaimsPrincipalFactory>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // Register Identity services
        services.AddScoped<IMemberService, MemberService>();
        services.AddScoped<IFamilyGroupService, FamilyGroupService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IInvitationService, InvitationService>();
        services.AddScoped<IMemberAccountService, DefaultMemberAccountService>();
        services.AddSingleton<IMembershipCardService, MembershipCardService>();
        // Mail transport for the module:
        //   File -> writes .eml files (development)
        //   Smtp -> sends through a mail server (production)
        //   Log -> explicitly report that no delivery takes place
        services.Configure<MailOptions>(configuration.GetSection("MembershipMail"));
        switch (mailMode)
        {
            case "file":
                services.TryAddScoped<IEmailSender, FileEmailSender>();
                break;
            case "smtp":
                services.TryAddScoped<IEmailSender, SmtpEmailSender>();
                break;
            case "log":
                services.TryAddScoped<IEmailSender, UndeliveredEmailSender>();
                break;
        }
        services.AddScoped<IValidator<Member>, MemberValidator>();

        services.AddSingleton<IEncryptionService>(encryptionService);

        // Initialize static encryption reference for EF Core value converters
        MembershipEncryption.Initialize(encryptionService);

        // Background purge service is strictly opt-in (disabled unless both module and MembershipPurge:Enabled are true)
        services.Configure<PurgeOptions>(configuration.GetSection("MembershipPurge"));
        if (Enabled && configuration.GetValue<bool>("MembershipPurge:Enabled"))
        {
            services.AddHostedService<PurgeService>();
        }

        services.AddMembershipAuthorization();

        // Opt-in bootstrap of the first Admin; configure credentials explicitly, especially in production.
        services.Configure<MembershipBootstrapOptions>(configuration.GetSection(MembershipBootstrapOptions.SectionName));
        services.AddHostedService<MembershipAdminBootstrapper>();

        // Forces password change for accounts flagged at bootstrap (applies to all membership pages).
        services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(o => o.Filters.Add<MustChangePasswordFilter>());

        return services;
    }
}