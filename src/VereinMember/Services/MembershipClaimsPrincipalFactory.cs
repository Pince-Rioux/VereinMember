using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VereinMember.Models;

namespace VereinMember.Services;

internal sealed class MembershipClaimsPrincipalFactory(
    UserManager<MembershipUser> users,
    RoleManager<IdentityRole> roles,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<MembershipUser, IdentityRole>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(MembershipUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (identity.HasClaim(MembershipAdminBootstrapper.MustChangePasswordClaimType, "true"))
        {
            // A temporary-password session must not carry roles, even on host-owned endpoints.
            foreach (var claim in identity.FindAll(identity.RoleClaimType).ToArray())
            {
                identity.RemoveClaim(claim);
            }
        }

        return identity;
    }
}
