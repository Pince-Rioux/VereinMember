using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VereinMember.Extensions;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.Areas.Membership.Pages.Members;

[Authorize(Policy = AuthorizationPolicies.MemberView)]
[RequireMembershipEnabled]
[ValidateAntiForgeryToken]
public class DetailsModel(
    IMemberService memberService,
    IInvitationService invitationService,
    IMemberAccountService accountService,
    UserManager<MembershipUser> userManager,
    IConfiguration configuration,
    ILogger<DetailsModel> logger) : PageModel
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new()
    {
        WriteIndented = true
    };

    public Member? Member { get; set; }

    public bool CanSeeAdministrativeDetails => MemberProfileVisibilityService.IsAdministrativeStaff(User);

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Member = await memberService.GetByIdAsync(id);
        if (Member == null)
        {
            return NotFound();
        }

        if (!CanSeeAdministrativeDetails)
        {
            var viewerEmail = User.Identity?.Name;
            var viewer = string.IsNullOrWhiteSpace(viewerEmail)
                ? null
                : await memberService.GetByEmailAsync(viewerEmail);
            MemberProfileVisibilityService.RedactForViewer(Member, viewer, User);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostResendInvitationAsync(int id)
    {
        if (!User.IsInRole("Admin") && !User.IsInRole("Editor"))
            return Forbid();

        var member = await memberService.GetByIdAsync(id);
        if (member == null)
            return NotFound();
        // Invitation activation can set/reset a password; never issue it for an existing account.
        if (member.Status == MemberStatus.Former || member.FirstName == "[erased]" ||
            string.IsNullOrWhiteSpace(member.Email) || await userManager.FindByEmailAsync(member.Email) != null)
        {
            TempData["Error"] = "Für dieses Mitglied kann keine Aktivierungseinladung ausgestellt werden.";
            return RedirectToPage(new { id });
        }

        if (await MembershipFormHelper.SendInvitationAsync(invitationService, accountService, Url, configuration, member, logger))
            TempData["Success"] = "Die neue Einladung wurde an den Mailtransport übergeben. Frühere Einladungslinks sind ungültig.";
        else
        {
            TempData["Error"] = "Der Einladungsversand ist unbestätigt. Bitte das Postfach prüfen; ein vorheriger Einladungslink kann ungültig sein.";
        }
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostExportAsync(int id)
    {
        if (!User.IsInRole("Admin") && !User.IsInRole("Editor"))
        {
            return Forbid();
        }

        var member = await memberService.GetByIdAsync(id);
        if (member == null)
        {
            return NotFound();
        }

        var export = new
        {
            exportDate = DateTime.UtcNow,
            requestedById = id,
            personalData = new
            {
                name = $"{member.FirstName} {member.LastName}",
                email = member.Email,
                phone = member.Phone,
                birthDate = member.BirthDate,
                address = new
                {
                    street = member.Street,
                    city = member.City,
                    zipCode = member.ZipCode,
                    country = member.Country
                },
                bankInfo = MembershipDisplay.MaskIban(member.BankIban),
                membership = new
                {
                    status = member.Status.ToString(),
                    joinedAt = member.JoinedAt,
                    department = member.Department?.Name,
                    fee = member.MembershipFee != null
                        ? new
                        {
                            name = member.MembershipFee.Name,
                            amount = member.MembershipFee.Amount,
                            interval = member.MembershipFee.Interval.ToString()
                        }
                        : null,
                    guardian = member.GuardianMember != null
                        ? $"{member.GuardianMember.FirstName} {member.GuardianMember.LastName}"
                        : (!string.IsNullOrWhiteSpace(member.GuardianFirstName) || !string.IsNullOrWhiteSpace(member.GuardianLastName)
                            ? $"{member.GuardianFirstName} {member.GuardianLastName}".Trim()
                            : null),
                    familyGroup = member.FamilyGroup?.Name
                },
                notes = member.Notes,
                createdAt = member.CreatedAt,
                updatedAt = member.UpdatedAt
            },
            dataRetentionPolicy = "Member data retained per club policy. See DSGVO_SECURITY.md"
        };

        var json = JsonSerializer.Serialize(export, ExportJsonOptions);
        return File(Encoding.UTF8.GetBytes(json), "application/json", $"mitglied-{id}-export.json");
    }

    public async Task<IActionResult> OnPostErasureAsync(int id)
    {
        if (!User.IsInRole("Admin"))
        {
            return Forbid();
        }

        try
        {
            await memberService.ErasureAsync(id, User.Identity?.Name ?? "system");
            TempData["Success"] = $"Personenbezogene Daten für Mitglied #{id} wurden gemäß DSGVO gelöscht.";
            return RedirectToPage("Index");
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToPage(new { id });
        }
    }
}
