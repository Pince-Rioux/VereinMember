namespace VereinMember.Services;

public interface IMembershipCardService
{
    bool IsConfigured { get; }

    IReadOnlyList<MembershipCard> CreateCards(
        IEnumerable<MembershipCardSubject> members,
        DateTimeOffset? issuedAt = null);

    string CreateOfflineVerifierHtml();
}
