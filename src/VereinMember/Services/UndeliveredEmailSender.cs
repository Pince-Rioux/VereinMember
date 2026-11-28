using VereinMail;

namespace VereinMember.Services;

// Log mode must not turn a non-delivery into a successful invitation.
internal sealed class UndeliveredEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, string body) =>
        Task.FromException(new InvalidOperationException("MembershipMail:Mode=Log does not deliver messages."));
}
