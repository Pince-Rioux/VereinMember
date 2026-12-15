using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VereinMember.Extensions;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.Areas.Membership.Pages;

[RequireMembershipEnabled]
[ValidateAntiForgeryToken]
public class ForgotPasswordModel(
    UserManager<MembershipUser> userManager,
    IMemberService memberService,
    IMemberAccountService accountService,
    IConfiguration configuration,
    ILogger<ForgotPasswordModel> logger) : PageModel
{
    [BindProperty]
    public ForgotPasswordInputModel Input { get; set; } = new();

    public bool IsSubmitted { get; private set; }

    public void OnGet()
    {
        IsSubmitted = TempData["PasswordResetRequested"] is true;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var email = Input.Email!.Trim();
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null && await userManager.HasPasswordAsync(user))
        {
            var accountEmail = user.Email ?? email;
            var member = await memberService.GetByEmailAsync(accountEmail);
            var mayResetPassword = member is null ||
                (member.Status != MemberStatus.Former &&
                 !string.Equals(member.FirstName, "[erased]", StringComparison.Ordinal));

            if (mayResetPassword)
            {
                try
                {
                    var token = await userManager.GeneratePasswordResetTokenAsync(user);
                    var resetUrl = ActivationUrlBuilder.BuildPasswordReset(accountEmail, token, configuration);
                    await accountService.SendPasswordResetEmailAsync(accountEmail, resetUrl);
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        "Password reset email outcome unconfirmed for user {UserId} ({ErrorType})",
                        user.Id,
                        exception.GetType().Name);
                }
            }
        }

        TempData["PasswordResetRequested"] = true;
        return RedirectToPage();
    }

    public sealed class ForgotPasswordInputModel
    {
        [Required(ErrorMessage = "Bitte geben Sie Ihre E-Mail-Adresse ein.")]
        [EmailAddress(ErrorMessage = "Bitte geben Sie eine gültige E-Mail-Adresse ein.")]
        public string? Email { get; set; }
    }
}
