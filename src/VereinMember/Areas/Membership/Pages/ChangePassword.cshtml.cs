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
public class ChangePasswordModel(
    UserManager<MembershipUser> userManager,
    SignInManager<MembershipUser> signInManager) : PageModel
{
    [BindProperty]
    public ChangePasswordInputModel Input { get; set; } = new();

    public bool IsForced { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await signInManager.ValidateSecurityStampAsync(User);
        if (user is null)
        {
            if (User.HasClaim(MembershipAdminBootstrapper.MustChangePasswordClaimType, "true"))
            {
                await signInManager.SignOutAsync();
            }

            return RedirectToPage("/Login", new { area = "Membership" });
        }

        IsForced = await MembershipAdminBootstrapper.HasMustChangeClaimAsync(userManager, user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await signInManager.ValidateSecurityStampAsync(User);
        if (user is null)
        {
            if (User.HasClaim(MembershipAdminBootstrapper.MustChangePasswordClaimType, "true"))
            {
                await signInManager.SignOutAsync();
            }

            return RedirectToPage("/Login", new { area = "Membership" });
        }

        IsForced = await MembershipAdminBootstrapper.HasMustChangeClaimAsync(userManager, user);

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (string.Equals(Input.CurrentPassword, Input.NewPassword, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "Das neue Passwort muss sich vom bisherigen unterscheiden.");
            return Page();
        }

        var result = await userManager.ChangePasswordAsync(user, Input.CurrentPassword!, Input.NewPassword!);
        if (!result.Succeeded)
        {
            var message = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
                ? "Das aktuelle Passwort ist falsch."
                : "Das neue Passwort erfüllt nicht die Anforderungen (mind. 8 Zeichen, Groß- und Kleinbuchstaben sowie eine Ziffer).";
            ModelState.AddModelError(string.Empty, message);
            return Page();
        }

        var claims = await userManager.GetClaimsAsync(user);
        foreach (var claim in claims.Where(c => c.Type == MembershipAdminBootstrapper.MustChangePasswordClaimType))
        {
            var claimRemoved = await userManager.RemoveClaimAsync(user, claim);
            if (!claimRemoved.Succeeded)
            {
                ModelState.AddModelError(string.Empty,
                    "Das Passwort wurde geändert, aber der Sicherheitsstatus konnte nicht aktualisiert werden. Bitte versuchen Sie es erneut.");
                await signInManager.RefreshSignInAsync(user);
                return Page();
            }
        }

        await signInManager.RefreshSignInAsync(user);

        if (await userManager.IsInRoleAsync(user, "Admin"))
        {
            return RedirectToPage("/Admin/Index", new { area = "Membership" });
        }

        return Redirect("~/Membership/Profile");
    }

    public sealed class ChangePasswordInputModel
    {
        [Required(ErrorMessage = "Bitte geben Sie Ihr aktuelles Passwort ein.")]
        [DataType(DataType.Password)]
        [Display(Name = "Aktuelles Passwort")]
        public string? CurrentPassword { get; set; }

        [Required(ErrorMessage = "Bitte geben Sie ein neues Passwort ein.")]
        [DataType(DataType.Password)]
        [Display(Name = "Neues Passwort")]
        public string? NewPassword { get; set; }

        [Required(ErrorMessage = "Bitte wiederholen Sie das neue Passwort.")]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Die Passwörter stimmen nicht überein.")]
        [Display(Name = "Neues Passwort wiederholen")]
        public string? ConfirmPassword { get; set; }
    }
}
