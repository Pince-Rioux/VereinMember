using VereinMember.Models;

namespace VereinMember.Services;

/// <summary>Profile display and active membership card details for a family member.</summary>
public sealed record FamilyMemberSummary(
    int Id,
    string FirstName,
    string LastName,
    MemberStatus Status,
    int? DepartmentId,
    ProfileFieldVisibility FirstNameVisibility,
    ProfileFieldVisibility LastNameVisibility);
