namespace VereinMember.Services;

/// <summary>
/// Opt-in bootstrap of the first membership administrator.
/// Disabled by default. Enable for one controlled startup with an unused email and a secret initial password.
/// The membership database and all migrations must be applied before startup.
/// Environment variables: Membership__BootstrapAdmin__Enabled=true,
/// Membership__BootstrapAdmin__Email=admin@example.org. Store the initial password as a secret.
/// </summary>
public sealed class MembershipBootstrapOptions
{
    public const string SectionName = "Membership:BootstrapAdmin";

    public bool Enabled { get; set; }

    public string Email { get; set; } = string.Empty;

    /// <summary>The initial password, which must satisfy the configured Identity password policy.</summary>
    public string InitialPassword { get; set; } = string.Empty;

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Email))
        {
            throw new InvalidOperationException(
                $"{SectionName}:Email must be configured when membership bootstrap is enabled.");
        }

        if (string.IsNullOrWhiteSpace(InitialPassword))
        {
            throw new InvalidOperationException(
                $"{SectionName}:InitialPassword must be configured when membership bootstrap is enabled.");
        }
    }
}
