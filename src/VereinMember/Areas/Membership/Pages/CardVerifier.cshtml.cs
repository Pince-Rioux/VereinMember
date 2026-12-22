using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VereinMember.Extensions;
using VereinMember.Services;

namespace VereinMember.Areas.Membership.Pages;

[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
[RequireMembershipEnabled]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class CardVerifierModel(IMembershipCardService membershipCardService) : PageModel
{
    public bool IsConfigured => membershipCardService.IsConfigured;

    public IActionResult OnGet()
    {
        return Page();
    }

    public IActionResult OnGetOffline()
    {
        if (!membershipCardService.IsConfigured)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        Response.Headers["Cache-Control"] = "no-store";
        return File(
            Encoding.UTF8.GetBytes(membershipCardService.CreateOfflineVerifierHtml()),
            "text/html; charset=utf-8",
            "vcn-card-verifier.html");
    }
}
