namespace VereinMember.Services;

/// <summary>
/// Opt-in bootstrap of the first membership administrator.
/// Disabled by default. Intended for test/development databases only.
/// Example (environment): Membership__BootstrapAdmin__Enabled=true
/// </summary>
public sealed class MembershipBootstrapOptions
{
    public const string SectionName = "Membership:BootstrapAdmin";

    public bool Enabled { get; set; }

    public string Email { get; set; } = "admin@clubsite.test";

    /// <summary>Initial password. The account must change it at first login.</summary>
    public string InitialPassword { get; set; } = "Password";
}
