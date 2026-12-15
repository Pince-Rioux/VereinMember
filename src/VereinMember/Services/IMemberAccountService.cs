namespace VereinMember.Services;

/// <summary>
/// Abstraction for membership account and invitation operations backed by the
/// library's independent Identity store and configured email sender.
/// </summary>
public interface IMemberAccountService
{
    /// <summary>
    /// Sets the password for a member's Identity account.
    /// Called when a member accepts an invitation (Magic-Link) and sets their password.
    /// Should create the Identity user if one doesn't exist yet,
    /// hash the password, and persist it.
    /// </summary>
    /// <param name="email">The member's email address (Identity username).</param>
    /// <param name="password">The new password to set.</param>
    /// <returns>True on success, false on failure.</returns>
    Task<bool> SetPasswordAsync(string email, string password);

    /// <summary>
    /// Sends an invitation email to a new member with a Magic-Link.
    /// The link contains the token for password set.
    /// </summary>
    /// <param name="email">Recipient email address.</param>
    /// <param name="memberName">Display name for the salutation.</param>
    /// <param name="inviteUrl">Full URL to the activation page with token.</param>
    Task SendInvitationEmailAsync(string email, string memberName, string inviteUrl);

    /// <summary>
    /// Sends a password-reset link to an existing membership account.
    /// </summary>
    Task SendPasswordResetEmailAsync(string email, string resetUrl);
}