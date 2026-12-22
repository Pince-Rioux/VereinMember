using System.Security.Claims;
using VereinMember.Models;

namespace VereinMember.Services;

public static class MemberProfileVisibilityService
{
    public static bool IsAdministrativeStaff(ClaimsPrincipal? user) =>
        user?.IsInRole("Admin") == true || user?.IsInRole("Editor") == true;

    public static bool CanView(
        ProfileFieldVisibility visibility,
        Member target,
        Member? viewer,
        ClaimsPrincipal? user)
    {
        if (IsAdministrativeStaff(user) ||
            (viewer?.Id == target.Id) ||
            string.Equals(user?.Identity?.Name, target.Email, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return visibility switch
        {
            ProfileFieldVisibility.Everyone => true,
            ProfileFieldVisibility.MyTeams =>
                viewer?.DepartmentId is int teamId && target.DepartmentId == teamId,
            ProfileFieldVisibility.Trainers =>
                user?.IsInRole("Viewer") == true || user?.IsInRole("Trainer") == true,
            ProfileFieldVisibility.OnlyMe => false,
            _ => false
        };
    }

    public static void RedactForViewer(Member target, Member? viewer, ClaimsPrincipal user)
    {
        if (IsAdministrativeStaff(user) ||
            viewer?.Id == target.Id ||
            string.Equals(user?.Identity?.Name, target.Email, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!CanView(target.FirstNameVisibility, target, viewer, user))
            target.FirstName = string.Empty;
        if (!CanView(target.LastNameVisibility, target, viewer, user))
            target.LastName = string.Empty;
        if (!CanView(target.EmailVisibility, target, viewer, user))
            target.Email = string.Empty;
        if (!CanView(target.PhoneVisibility, target, viewer, user))
            target.Phone = null;
        if (!CanView(target.BirthDateVisibility, target, viewer, user))
            target.BirthDate = default;
        if (!CanView(target.StreetVisibility, target, viewer, user))
            target.Street = null;
        if (!CanView(target.ZipCodeVisibility, target, viewer, user))
            target.ZipCode = null;
        if (!CanView(target.CityVisibility, target, viewer, user))
            target.City = null;
        if (!CanView(target.CountryVisibility, target, viewer, user))
            target.Country = null;
        if (!CanView(target.NotesVisibility, target, viewer, user))
            target.Notes = null;

        target.BankIban = null;
        target.BankBic = null;
        target.Department = null;
        target.MembershipFee = null;
        target.GuardianMember = null;
        target.GuardianFirstName = null;
        target.GuardianLastName = null;
        target.GuardianEmail = null;
        target.GuardianPhone = null;
        target.FamilyGroup = null;
    }
}
