using System.ComponentModel.DataAnnotations;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using VereinMember.Data;
using VereinMember.Extensions;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.Areas.Membership.Pages.Members;

[Authorize(Policy = AuthorizationPolicies.MemberWrite)]
[RequireMembershipEnabled]
[ValidateAntiForgeryToken]
public class EditModel(
    IMemberService memberService,
    IValidator<Member> validator,
    MembershipDbContext context) : PageModel
{
    [BindProperty]
    public EditMemberInputModel Input { get; set; } = new();

    public List<SelectListItem> FeeOptions { get; set; } = [];
    public List<SelectListItem> DepartmentOptions { get; set; } = [];
    public List<SelectListItem> GuardianOptions { get; set; } = [];
    public List<SelectListItem> FamilyGroupOptions { get; set; } = [];
    public IReadOnlyList<SelectListItem> VisibilityOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var member = await memberService.GetByIdAsync(id);
        if (member == null)
        {
            return NotFound();
        }

        Input = EditMemberInputModel.FromMember(member);
        await LoadOptionsAsync(id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var member = Input.ToMember();

        if (!BirthDateHelper.TryComposeBirthDate(member, Input.BirthDay, Input.BirthMonth, Input.BirthYear, ModelState.AddModelError, "Input.BirthDate"))
        {
            await LoadOptionsAsync(Input.Id);
            return Page();
        }

        var validationResult = await validator.ValidateAsync(member);
        if (!validationResult.IsValid)
        {
            foreach (var error in validationResult.Errors)
            {
                ModelState.AddModelError($"Input.{error.PropertyName}", error.ErrorMessage);
            }

            await LoadOptionsAsync(Input.Id);
            return Page();
        }

        try
        {
            var performedBy = User.Identity?.Name ?? "system";
            var updated = await memberService.UpdateAsync(member, performedBy);
            TempData["Success"] = $"Mitglied „{updated.FirstName} {updated.LastName}“ erfolgreich aktualisiert.";
            return RedirectToPage("Index");
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadOptionsAsync(Input.Id);
            return Page();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    private async Task LoadOptionsAsync(int excludeMemberId)
    {
        FeeOptions = await MembershipFormHelper.LoadFeeOptionsAsync(context);
        DepartmentOptions = await MembershipFormHelper.LoadDepartmentOptionsAsync(context);
        GuardianOptions = await MembershipFormHelper.LoadGuardianOptionsAsync(context, excludeMemberId);
        FamilyGroupOptions = await MembershipFormHelper.LoadFamilyGroupOptionsAsync(context);
        VisibilityOptions = MembershipFormHelper.LoadProfileVisibilityOptions();
    }

    public sealed class EditMemberInputModel
    {
        public int Id { get; set; }
        public byte[] ConcurrencyToken { get; set; } = [];

        [Display(Name = "Vorname")]
        public string? FirstName { get; set; }

        [Display(Name = "Nachname")]
        public string? LastName { get; set; }

        [Display(Name = "E-Mail")]
        public string? Email { get; set; }

        [Display(Name = "Telefon")]
        public string? Phone { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility EmailVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility PhoneVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        public int? BirthDay { get; set; }
        public int? BirthMonth { get; set; }
        public int? BirthYear { get; set; }

        [Display(Name = "Geburtsdatum")]
        public DateTime? BirthDate { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility BirthDateVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [Display(Name = "Beitragsgruppe")]
        public int MembershipFeeId { get; set; }

        [Display(Name = "Abteilung")]
        public int? DepartmentId { get; set; }

        [Display(Name = "Erziehungsberechtigter")]
        public int? GuardianMemberId { get; set; }

        public string? GuardianFirstName { get; set; }
        public string? GuardianLastName { get; set; }
        public string? GuardianEmail { get; set; }
        public string? GuardianPhone { get; set; }

        [Display(Name = "Familie")]
        public int? FamilyGroupId { get; set; }

        [Display(Name = "Straße")]
        public string? Street { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility StreetVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [Display(Name = "PLZ")]
        public string? ZipCode { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility ZipCodeVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [Display(Name = "Ort")]
        public string? City { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility CityVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [Display(Name = "Land")]
        public string? Country { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility CountryVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [Display(Name = "Notizen")]
        public string? Notes { get; set; }

        [EnumDataType(typeof(ProfileFieldVisibility))]
        public ProfileFieldVisibility NotesVisibility { get; set; } = ProfileFieldVisibility.OnlyMe;

        [Display(Name = "IBAN")]
        public string? BankIban { get; set; }

        [Display(Name = "BIC")]
        public string? BankBic { get; set; }

        public static EditMemberInputModel FromMember(Member member) => new()
        {
            Id = member.Id,
            ConcurrencyToken = member.ConcurrencyToken,
            FirstName = member.FirstName,
            LastName = member.LastName,
            Email = member.Email,
            EmailVisibility = member.EmailVisibility,
            Phone = member.Phone,
            PhoneVisibility = member.PhoneVisibility,
            BirthDay = member.BirthDate.Year > 1 ? member.BirthDate.Day : null,
            BirthMonth = member.BirthDate.Year > 1 ? member.BirthDate.Month : null,
            BirthYear = member.BirthDate.Year > 1 ? member.BirthDate.Year : null,
            BirthDateVisibility = member.BirthDateVisibility,
            MembershipFeeId = member.MembershipFeeId,
            DepartmentId = member.DepartmentId,
            GuardianMemberId = member.GuardianMemberId,
            GuardianFirstName = member.GuardianFirstName,
            GuardianLastName = member.GuardianLastName,
            GuardianEmail = member.GuardianEmail,
            GuardianPhone = member.GuardianPhone,
            FamilyGroupId = member.FamilyGroupId,
            Street = member.Street,
            StreetVisibility = member.StreetVisibility,
            ZipCode = member.ZipCode,
            ZipCodeVisibility = member.ZipCodeVisibility,
            City = member.City,
            CityVisibility = member.CityVisibility,
            Country = member.Country,
            CountryVisibility = member.CountryVisibility,
            Notes = member.Notes,
            NotesVisibility = member.NotesVisibility,
            BankIban = member.BankIban,
            BankBic = member.BankBic
        };

        public Member ToMember() => new()
        {
            Id = Id,
            ConcurrencyToken = ConcurrencyToken,
            FirstName = FirstName?.Trim() ?? string.Empty,
            LastName = LastName?.Trim() ?? string.Empty,
            Email = Email?.Trim() ?? string.Empty,
            EmailVisibility = EmailVisibility,
            Phone = MembershipFormHelper.TrimToNull(Phone),
            PhoneVisibility = PhoneVisibility,
            BirthDateVisibility = BirthDateVisibility,
            MembershipFeeId = MembershipFeeId,
            DepartmentId = DepartmentId,
            GuardianMemberId = GuardianMemberId,
            GuardianFirstName = MembershipFormHelper.TrimToNull(GuardianFirstName),
            GuardianLastName = MembershipFormHelper.TrimToNull(GuardianLastName),
            GuardianEmail = MembershipFormHelper.TrimToNull(GuardianEmail),
            GuardianPhone = MembershipFormHelper.TrimToNull(GuardianPhone),
            FamilyGroupId = FamilyGroupId,
            Street = MembershipFormHelper.TrimToNull(Street),
            StreetVisibility = StreetVisibility,
            ZipCode = MembershipFormHelper.TrimToNull(ZipCode),
            ZipCodeVisibility = ZipCodeVisibility,
            City = MembershipFormHelper.TrimToNull(City),
            CityVisibility = CityVisibility,
            Country = MembershipFormHelper.TrimToNull(Country),
            CountryVisibility = CountryVisibility,
            Notes = MembershipFormHelper.TrimToNull(Notes),
            NotesVisibility = NotesVisibility,
            BankIban = MembershipFormHelper.TrimToNull(BankIban),
            BankBic = MembershipFormHelper.TrimToNull(BankBic)
        };
    }
}
