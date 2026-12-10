using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VereinMember.Areas.Membership.Pages;
using VereinMember.Extensions;

namespace VereinMember.Tests.Services;

public class MembershipBootstrapHardeningTests
{
    [Fact]
    public void BootstrapOptions_RequireExplicitCredentials()
    {
        var options = new MembershipBootstrapOptions();

        var missingEmail = () => options.Validate();
        missingEmail.Should().Throw<InvalidOperationException>().WithMessage("*Email*");

        options.Email = "admin@example.org";
        var missingPassword = () => options.Validate();
        missingPassword.Should().Throw<InvalidOperationException>().WithMessage("*InitialPassword*");

        options.InitialPassword = "StrongPassword123";
        var validOptions = () => options.Validate();
        validOptions.Should().NotThrow();
    }

    [Fact]
    public void ForcedPasswordFilter_RecognizesMembershipByAreaName()
    {
        var descriptor = new PageActionDescriptor
        {
            AreaName = "Membership",
            ViewEnginePath = "/Members/Index",
            RelativePath = "Pages/Members/Index.cshtml"
        };

        MustChangePasswordFilter.IsMembershipPage(descriptor).Should().BeTrue();
    }

    [Theory]
    [InlineData("/Areas/Membership/Pages/ChangePassword.cshtml", true)]
    [InlineData("Areas/Membership/Pages/Login.cshtml", true)]
    [InlineData("Areas/Membership/Pages/Logout.cshtml", true)]
    [InlineData("/Membership/ChangePassword", true)]
    [InlineData("/Membership/Admin/Index", false)]
    public void ForcedPasswordFilter_AllowsOnlyPasswordAndAuthenticationPages(string path, bool expected)
    {
        var descriptor = new PageActionDescriptor
        {
            AreaName = "Membership",
            RelativePath = path,
            ViewEnginePath = path
        };

        MustChangePasswordFilter.IsAllowedPage(descriptor).Should().Be(expected);
    }

    [Fact]
    public async Task ChangePassword_RemainsForcedWhenClaimRemovalFails()
    {
        var user = new MembershipUser { Id = "admin-id", Email = "admin@clubsite.test" };
        var claim = new Claim(MembershipAdminBootstrapper.MustChangePasswordClaimType, "true");
        var userManager = CreateUserManager();
        userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        userManager.Setup(m => m.GetClaimsAsync(user)).ReturnsAsync([claim]);
        userManager.Setup(m => m.ChangePasswordAsync(user, "Password", "Secure123"))
            .ReturnsAsync(IdentityResult.Success);
        userManager.Setup(m => m.RemoveClaimAsync(user, claim))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "ClaimStoreFailure" }));

        var signInManager = CreateSignInManager(userManager.Object);
        signInManager.Setup(m => m.ValidateSecurityStampAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        signInManager.Setup(m => m.RefreshSignInAsync(user)).Returns(Task.CompletedTask);

        var model = new ChangePasswordModel(userManager.Object, signInManager.Object)
        {
            PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext(
                new Microsoft.AspNetCore.Mvc.ActionContext(
                    new DefaultHttpContext(),
                    new Microsoft.AspNetCore.Routing.RouteData(),
                    new PageActionDescriptor())),
            Input = new ChangePasswordModel.ChangePasswordInputModel
            {
                CurrentPassword = "Password",
                NewPassword = "Secure123",
                ConfirmPassword = "Secure123"
            }
        };

        var result = await model.OnPostAsync();

        result.Should().BeOfType<PageResult>();
        model.ModelState.IsValid.Should().BeFalse();
        signInManager.Verify(m => m.RefreshSignInAsync(user), Times.Once);
    }

    private static Mock<UserManager<MembershipUser>> CreateUserManager()
    {
        return new Mock<UserManager<MembershipUser>>(
            Mock.Of<IUserStore<MembershipUser>>(),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<MembershipUser>(),
            Array.Empty<IUserValidator<MembershipUser>>(),
            Array.Empty<IPasswordValidator<MembershipUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            Mock.Of<IServiceProvider>(),
            Mock.Of<ILogger<UserManager<MembershipUser>>>());
    }

    private static Mock<SignInManager<MembershipUser>> CreateSignInManager(
        UserManager<MembershipUser> userManager)
    {
        return new Mock<SignInManager<MembershipUser>>(
            userManager,
            Mock.Of<IHttpContextAccessor>(),
            Mock.Of<IUserClaimsPrincipalFactory<MembershipUser>>(),
            Options.Create(new IdentityOptions()),
            Mock.Of<ILogger<SignInManager<MembershipUser>>>(),
            Mock.Of<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<MembershipUser>>());
    }
}
