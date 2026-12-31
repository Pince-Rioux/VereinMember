using Microsoft.AspNetCore.Mvc.Rendering;
using VereinMember.Models;

namespace VereinMember.Areas.Membership.ViewModels;

public sealed record DateSelectsViewModel(
    string Prefix,
    int? Day,
    int? Month,
    int? Year,
    string SelectCssClass = "form-select",
    string? IdPrefix = null);

public sealed record AddressFieldsViewModel(
    string? Street,
    string? ZipCode,
    string? City,
    string? Country,
    string FieldPrefix = "Input.",
    bool ShowHeading = false,
    IEnumerable<SelectListItem>? VisibilityOptions = null,
    ProfileFieldVisibility StreetVisibility = ProfileFieldVisibility.OnlyMe,
    ProfileFieldVisibility ZipCodeVisibility = ProfileFieldVisibility.OnlyMe,
    ProfileFieldVisibility CityVisibility = ProfileFieldVisibility.OnlyMe,
    ProfileFieldVisibility CountryVisibility = ProfileFieldVisibility.OnlyMe);

public sealed record GuardianFieldsViewModel(
    bool ShowMemberSelector,
    int? GuardianMemberId,
    IEnumerable<SelectListItem>? GuardianOptions,
    string? GuardianFirstName,
    string? GuardianLastName,
    string? GuardianEmail,
    string? GuardianPhone,
    string FieldPrefix = "Input.",
    bool InitiallyHidden = true,
    bool KeepVisibleIfPopulated = false,
    string HeadingText = "Erziehungsberechtigter",
    string HeadingClass = "border-bottom pb-2 mt-2",
    string? IntroText = null);

public sealed record FamilyMembersEditorViewModel(
    bool ShowJoinedAt,
    string IntroText,
    string InitialRowsJson,
    bool ShowHrBefore = false);
