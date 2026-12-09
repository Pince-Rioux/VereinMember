using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VereinMember.Models;
using VereinMember.Services;

namespace VereinMember.Extensions;

/// <summary>
/// Redirects authenticated membership users with the must-change-password claim to
/// the password change page for every membership page except the allowed ones.
/// Applied globally, so direct URLs cannot bypass the forced change.
/// </summary>
public sealed class MustChangePasswordFilter(UserManager<MembershipUser> userManager) : IAsyncPageFilter
{
    private static readonly string[] AllowedRelativePaths =
    [
        "/Areas/Membership/Pages/ChangePassword.cshtml",
        "/Areas/Membership/Pages/Login.cshtml",
        "/Areas/Membership/Pages/Logout.cshtml"
    ];

    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        var relativePath = (context.ActionDescriptor as Microsoft.AspNetCore.Mvc.RazorPages.PageActionDescriptor)?.RelativePath ?? string.Empty;
        var isMembershipPage = relativePath.Contains("/Areas/Membership/", StringComparison.OrdinalIgnoreCase);
        var isAllowed = AllowedRelativePaths.Any(p => relativePath.EndsWith(p, StringComparison.OrdinalIgnoreCase));

        if (isMembershipPage && !isAllowed && context.HttpContext.User.Identity?.IsAuthenticated == true)
        {
            var user = await userManager.GetUserAsync(context.HttpContext.User);
            if (user is not null && await MembershipAdminBootstrapper.HasMustChangeClaimAsync(userManager, user))
            {
                context.Result = new RedirectToPageResult("/ChangePassword", new { area = "Membership" });
                return;
            }
        }

        await next();
    }
}
