using System.ComponentModel.DataAnnotations;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VereinMember.Areas.Membership.ViewModels;
using VereinMember.Extensions;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.Areas.Membership.Pages;

[Authorize]
[RequireMembershipEnabled]
[ValidateAntiForgeryToken]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ProfileModel(
    IMemberService memberService,
    IFamilyGroupService familyGroupService,
    IValidator<Member> validator,
    IInvitationService? invitationService = null,
    IMemberAccountService? accountService = null,
    IConfiguration? configuration = null,
    ILogger<ProfileModel>? logger = null,
    IMembershipCardService? membershipCardService = null) : PageModel
{
    public Member? Member { get; set; }

    public IReadOnlyList<FamilyMemberSummary> FamilyMembers { get; private set; } = [];

    public IReadOnlyList<MembershipCard> MembershipCards { get; private set; } = [];

    public IReadOnlyList<SelectListItem> VisibilityOptions { get; private set; } = [];

    public bool CardsUnavailable => membershipCardService?.IsConfigured != true;

    [BindProperty]
    public FamilyMemberInput NewFamilyMember { get; set; } = new();

    public string? FamilyDisplayName => Member?.FamilyGroup is { } group
        ? (string.IsNullOrWhiteSpace(group.Name) ? $"Familie #{group.Id}" : group.Name)
        : null;

    public string GuardianDisplayName => Member?.GuardianMember is { } guardian
        ? $"{guardian.FirstName} {guardian.LastName}".Trim()
        : $"{Member?.GuardianFirstName} {Member?.GuardianLastName}".Trim();

    public string? GuardianEmail => Member?.GuardianMember is { } guardian
        ? guardian.Email
        : Member?.GuardianEmail;

    public string? GuardianPhone => Member?.GuardianMember is { } guardian
        ? guardian.Phone
        : Member?.GuardianPhone;

    [BindProperty]
    public ProfileUpdateInputModel Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        var email = User.Identity?.Name;
        if (string.IsNullOrEmpty(email))
        {
            return Challenge();
        }

        var member = await memberService.GetByEmailAsync(email);
        if (member == null)
        {
            return NotFound();
        }

        Member = member;
        Input = ProfileUpdateInputModel.FromMember(member);
        LoadVisibilityOptions();
        await LoadFamilyMembersAsync(member);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var email = User.Identity?.Name;
        if (string.IsNullOrEmpty(email))
        {
            return Challenge();
        }

        var currentMember = await memberService.GetByEmailAsync(email);
        if (currentMember == null)
        {
            return NotFound();
        }

        if (currentMember.Id != Input.Id)
        {
            return Forbid();
        }

        var bankIban = MembershipFormHelper.TrimToNull(Input.BankIban);
        if (!string.IsNullOrWhiteSpace(currentMember.BankIban) && bankIban is null)
        {
            ModelState.AddModelError("Input.BankIban", "Eine vorhandene IBAN kann im Profil nicht entfernt werden.");
        }
        else if (!string.Equals(bankIban, currentMember.BankIban, StringComparison.Ordinal))
        {
            var ibanValidation = await validator.ValidateAsync(
                new Member { BankIban = bankIban },
                options => options.IncludeProperties(member => member.BankIban));
            foreach (var error in ibanValidation.Errors)
            {
                ModelState.AddModelError($"Input.{error.PropertyName}", error.ErrorMessage);
            }
        }

        if (!ModelState.IsValid)
        {
            Member = currentMember;
            LoadVisibilityOptions();
            await LoadFamilyMembersAsync(currentMember);
            return Page();
        }

        try
        {
            var updatePayload = new Member
            {
                Id = currentMember.Id,
                FirstName = Input.FirstName.Trim(),
                LastName = Input.LastName.Trim(),
                Phone = string.IsNullOrWhiteSpace(Input.Phone) ? null : Input.Phone.Trim(),
                Street = string.IsNullOrWhiteSpace(Input.Street) ? null : Input.Street.Trim(),
                ZipCode = string.IsNullOrWhiteSpace(Input.ZipCode) ? null : Input.ZipCode.Trim(),
                City = string.IsNullOrWhiteSpace(Input.City) ? null : Input.City.Trim(),
                Country = string.IsNullOrWhiteSpace(Input.Country) ? null : Input.Country.Trim(),
                Notes = string.IsNullOrWhiteSpace(Input.Notes) ? null : Input.Notes.Trim(),
                FirstNameVisibility = Input.FirstNameVisibility,
                LastNameVisibility = Input.LastNameVisibility,
                EmailVisibility = Input.EmailVisibility,
                PhoneVisibility = Input.PhoneVisibility,
                BirthDateVisibility = Input.BirthDateVisibility,
                StreetVisibility = Input.StreetVisibility,
                ZipCodeVisibility = Input.ZipCodeVisibility,
                CityVisibility = Input.CityVisibility,
                CountryVisibility = Input.CountryVisibility,
                NotesVisibility = Input.NotesVisibility,
                ConcurrencyToken = Input.ConcurrencyToken,

                // Immutable / admin-controlled fields preserved from stored member
                Email = currentMember.Email,
                BirthDate = currentMember.BirthDate,
                MembershipFeeId = currentMember.MembershipFeeId,
                DepartmentId = currentMember.DepartmentId,
                GuardianMemberId = currentMember.GuardianMemberId,
                FamilyGroupId = currentMember.FamilyGroupId,
                BankIban = bankIban,
                BankBic = currentMember.BankBic,
                Status = currentMember.Status
            };

            await memberService.UpdateOwnProfileAsync(currentMember.Id, updatePayload, email);
            TempData["Success"] = "Profil erfolgreich aktualisiert.";
            return RedirectToPage();
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            Member = currentMember;
            LoadVisibilityOptions();
            await LoadFamilyMembersAsync(currentMember);
            return Page();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    public async Task<IActionResult> OnPostAddFamilyMemberAsync()
    {
        // This form does not post profile fields, so their validation must not block this handler.
        foreach (var key in ModelState.Keys
                     .Where(key => key.Equals(nameof(Input), StringComparison.OrdinalIgnoreCase)
                                   || key.StartsWith($"{nameof(Input)}.", StringComparison.OrdinalIgnoreCase))
                     .ToArray())
        {
            ModelState.Remove(key);
        }
        ModelState.Remove(nameof(ProfileUpdateInputModel.FirstName));
        ModelState.Remove(nameof(ProfileUpdateInputModel.LastName));

        var email = User.Identity?.Name;
        if (string.IsNullOrEmpty(email))
        {
            return Challenge();
        }

        var currentMember = await memberService.GetByEmailAsync(email);
        if (currentMember == null)
        {
            return NotFound();
        }

        Member = currentMember;
        Input = ProfileUpdateInputModel.FromMember(currentMember);
        LoadVisibilityOptions();
        await LoadFamilyMembersAsync(currentMember);

        if (currentMember.FamilyGroupId is not int familyGroupId)
        {
            return Forbid();
        }

        if (currentMember.MembershipFee?.Category != FeeCategory.Family)
        {
            ModelState.AddModelError(string.Empty, "Nur Mitglieder einer Familien-Beitragsgruppe können Familienmitglieder hinzufügen.");
            return Page();
        }

        if (NewFamilyMember.IsEmpty)
        {
            ModelState.AddModelError(string.Empty, "Bitte geben Sie die Daten des neuen Familienmitglieds ein.");
            return Page();
        }

        var member = new Member
        {
            FirstName = NewFamilyMember.FirstName?.Trim() ?? string.Empty,
            LastName = NewFamilyMember.LastName?.Trim() ?? string.Empty,
            Email = NewFamilyMember.Email?.Trim() ?? string.Empty,
            MembershipFeeId = currentMember.MembershipFeeId,
            Street = currentMember.Street,
            ZipCode = currentMember.ZipCode,
            City = currentMember.City,
            Country = currentMember.Country,
            FamilyGroupId = familyGroupId
        };

        if (string.IsNullOrWhiteSpace(member.FirstName))
            ModelState.AddModelError("NewFamilyMember.FirstName", "Vorname ist erforderlich.");
        if (string.IsNullOrWhiteSpace(member.LastName))
            ModelState.AddModelError("NewFamilyMember.LastName", "Nachname ist erforderlich.");
        if (string.IsNullOrWhiteSpace(member.Email))
            ModelState.AddModelError("NewFamilyMember.Email", "E-Mail ist erforderlich.");

        if (!BirthDateHelper.TryComposeBirthDate(
                member,
                NewFamilyMember.BirthDay,
                NewFamilyMember.BirthMonth,
                NewFamilyMember.BirthYear,
                ModelState.AddModelError,
                "NewFamilyMember.BirthDate"))
        {
            return Page();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var created = await memberService.AddFamilyMemberAsync(familyGroupId, member, email);
            if (invitationService != null && accountService != null)
            {
                var invitationSubmitted = await MembershipFormHelper.SendInvitationAsync(
                    invitationService,
                    accountService,
                    Url,
                    configuration,
                    created,
                    logger);
                if (!invitationSubmitted)
                {
                    TempData["InvitationUnconfirmed"] = true;
                }
            }

            TempData["Success"] = "Familienmitglied wurde hinzugefügt und erhält eine Einladungs-E-Mail.";
            return RedirectToPage();
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return Page();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    private async Task LoadFamilyMembersAsync(Member member)
    {
        if (member.FamilyGroupId is int familyGroupId)
        {
            var familyMembers = await familyGroupService.GetFamilyMembersAsync(familyGroupId);
            FamilyMembers = familyMembers.Select(familyMember =>
            {
                var target = new Member
                {
                    Id = familyMember.Id,
                    DepartmentId = familyMember.DepartmentId
                };
                return familyMember with
                {
                    FirstName = MemberProfileVisibilityService.CanView(
                        familyMember.FirstNameVisibility, target, member, User)
                        ? familyMember.FirstName
                        : string.Empty,
                    LastName = MemberProfileVisibilityService.CanView(
                        familyMember.LastNameVisibility, target, member, User)
                        ? familyMember.LastName
                        : string.Empty
                };
            }).ToArray();
        }
        else
        {
            FamilyMembers = [];
        }

        if (membershipCardService?.IsConfigured != true)
        {
            MembershipCards = [];
            return;
        }

        var cardSubjects = new List<MembershipCardSubject>
        {
            new(member.Id, member.FirstName, member.LastName, member.Status)
        };
        cardSubjects.AddRange(FamilyMembers
            .Where(familyMember =>
                familyMember.Id != member.Id &&
                !string.IsNullOrWhiteSpace(familyMember.FirstName) &&
                !string.IsNullOrWhiteSpace(familyMember.LastName))
            .Select(familyMember => new MembershipCardSubject(
                familyMember.Id,
                familyMember.FirstName,
                familyMember.LastName,
                familyMember.Status)));
        MembershipCards = membershipCardService.CreateCards(cardSubjects);
    }

    private void LoadVisibilityOptions()
    {
        VisibilityOptions =
        [
            new SelectListItem("Alle", ProfileFieldVisibility.Everyone.ToString()),
            new SelectListItem("Meine Teams", ProfileFieldVisibility.MyTeams.ToString()),
            new SelectListItem("Trainer", ProfileFieldVisibility.Trainers.ToString()),
            new SelectListItem("Nur ich", ProfileFieldVisibility.OnlyMe.ToString())
        ];
    }

    public sealed class ProfileUpdateInputModel
    {
        public int Id { get; set; }
        public byte[] ConcurrencyToken { get; set; } = [];

        [Required(ErrorMessage = "Vorname ist erforderlich.")]
        [MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nachname ist erforderlich.")]
        [MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Phone { get; set; }

        [MaxLength(200)]
        public string? Street { get; set; }

        [MaxLength(20)]
        public string? ZipCode { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? Country { get; set; }

        [MaxLength(2000)]
        public string? Notes { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility FirstNameVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility LastNameVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility EmailVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility PhoneVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility BirthDateVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility StreetVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility ZipCodeVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility CityVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility CountryVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility NotesVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [Display(Name = "IBAN")]
        [MaxLength(42)]
        public string? BankIban { get; set; }

        public static ProfileUpdateInputModel FromMember(Member member) => new()
        {
            Id = member.Id,
            ConcurrencyToken = member.ConcurrencyToken,
            FirstName = member.FirstName,
            LastName = member.LastName,
            Phone = member.Phone,
            Street = member.Street,
            ZipCode = member.ZipCode,
            City = member.City,
            Country = member.Country,
            Notes = member.Notes,
            BankIban = member.BankIban,
            FirstNameVisibility = member.FirstNameVisibility,
            LastNameVisibility = member.LastNameVisibility,
            EmailVisibility = member.EmailVisibility,
            PhoneVisibility = member.PhoneVisibility,
            BirthDateVisibility = member.BirthDateVisibility,
            StreetVisibility = member.StreetVisibility,
            ZipCodeVisibility = member.ZipCodeVisibility,
            CityVisibility = member.CityVisibility,
            CountryVisibility = member.CountryVisibility,
            NotesVisibility = member.NotesVisibility
        };
    }
}
