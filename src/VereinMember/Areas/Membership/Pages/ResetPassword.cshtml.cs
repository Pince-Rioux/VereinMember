using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VereinMember.Extensions;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.Areas.Membership.Pages;

[RequireMembershipEnabled]
[ValidateAntiForgeryToken]
public class ResetPasswordModel(
    UserManager<MembershipUser> userManager,
    IMemberService memberService) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Email { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Token { get; set; }

    [BindProperty]
    public ResetPasswordInputModel Input { get; set; } = new();

    public bool IsInvalidLink { get; private set; }

    public IActionResult OnGet()
    {
        SetSensitiveResponseHeaders();
        if (!HasResetLinkData())
        {
            IsInvalidLink = true;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        SetSensitiveResponseHeaders();
        if (!HasResetLinkData())
        {
            IsInvalidLink = true;
            return Page();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var email = Email!;
        var token = Token!;
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null || !await userManager.HasPasswordAsync(user))
        {
            IsInvalidLink = true;
            return Page();
        }

        var accountEmail = user.Email ?? email.Trim();
        var member = await memberService.GetByEmailAsync(accountEmail);
        if (member is not null &&
            (member.Status == MemberStatus.Former ||
             string.Equals(member.FirstName, "[erased]", StringComparison.Ordinal)))
        {
            IsInvalidLink = true;
            return Page();
        }

        var result = await userManager.ResetPasswordAsync(user, token, Input.Password!);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.InvalidToken)))
            {
                IsInvalidLink = true;
                return Page();
            }

            ModelState.AddModelError(string.Empty,
                "Das Passwort erfüllt nicht die Anforderungen: mindestens 8 Zeichen, Groß- und Kleinbuchstaben sowie eine Ziffer.");
            return Page();
        }

        TempData["PasswordResetSuccess"] = true;
        return RedirectToPage("/Login", new { area = "Membership" });
    }

    private void SetSensitiveResponseHeaders()
    {
        Response.Headers["Cache-Control"] = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
    }

    private bool HasResetLinkData() =>
        !string.IsNullOrWhiteSpace(Email) &&
        Email.Length <= 256 &&
        new EmailAddressAttribute().IsValid(Email) &&
        !string.IsNullOrWhiteSpace(Token) &&
        Token.Length <= 4096;

    public sealed class ResetPasswordInputModel
    {
        [Required(ErrorMessage = "Bitte geben Sie ein neues Passwort ein.")]
        [DataType(DataType.Password)]
        public string? Password { get; set; }

        [Required(ErrorMessage = "Bitte wiederholen Sie das neue Passwort.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Die Passwörter stimmen nicht überein.")]
        public string? ConfirmPassword { get; set; }
    }
}
