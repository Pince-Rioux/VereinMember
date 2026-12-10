using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VereinMember.Services;

namespace VereinMember.Extensions;

/// <summary>
/// Redirects authenticated membership users with the must-change-password claim to
/// the password change page for every membership page except the allowed ones.
/// Applied globally, so direct URLs cannot bypass the forced change.
/// </summary>
public sealed class MustChangePasswordFilter : IAsyncPageFilter
{
    private static readonly string[] AllowedPaths =
    [
        "Membership/ChangePassword",
        "Membership/Login",
        "Membership/Logout",
        "Areas/Membership/Pages/ChangePassword.cshtml",
        "Areas/Membership/Pages/Login.cshtml",
        "Areas/Membership/Pages/Logout.cshtml"
    ];

    internal static bool IsMembershipPage(PageActionDescriptor? descriptor)
    {
        if (descriptor is null)
        {
            return false;
        }
        if (string.Equals(descriptor.AreaName, "Membership", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var relativePath = Normalize(descriptor.RelativePath);
        var viewEnginePath = Normalize(descriptor.ViewEnginePath);
        return relativePath.Contains("Areas/Membership/", StringComparison.OrdinalIgnoreCase) ||
               viewEnginePath.StartsWith("Membership/", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsAllowedPage(PageActionDescriptor? descriptor)
    {
        if (descriptor is null)
        {
            return false;
        }

        var relativePath = Normalize(descriptor.RelativePath);
        var viewEnginePath = Normalize(descriptor.ViewEnginePath);
        return AllowedPaths.Any(path =>
            string.Equals(relativePath, path, StringComparison.OrdinalIgnoreCase) ||
            relativePath.EndsWith($"/{path}", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(viewEnginePath, path, StringComparison.OrdinalIgnoreCase) ||
            viewEnginePath.EndsWith($"/{path}", StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(string? path) =>
        (path ?? string.Empty).Replace('\\', '/').TrimStart('/');

    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        var descriptor = context.ActionDescriptor as PageActionDescriptor;
        var user = context.HttpContext.User;
        if (IsMembershipPage(descriptor) && !IsAllowedPage(descriptor) &&
            user.Identity?.IsAuthenticated == true &&
            user.HasClaim(MembershipAdminBootstrapper.MustChangePasswordClaimType, "true"))
        {
            context.Result = new RedirectToPageResult("/ChangePassword", new { area = "Membership" });
            return Task.CompletedTask;
        }

        return next();
    }
}
