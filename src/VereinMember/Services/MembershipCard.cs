namespace VereinMember.Services;

public sealed record MembershipCardSubject(
    int MemberNumber,
    string FirstName,
    string LastName,
    Models.MemberStatus Status);

public sealed record MembershipCard(
    int MemberNumber,
    string FullName,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string CenterLabel,
    string QrPayload,
    string QrSvg);
