using VereinMember.Data;
using VereinMember.Extensions;
using VereinMember.Models;
using VereinMember.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace VereinMember.Areas.Membership.Pages.Members;

[Authorize(Policy = AuthorizationPolicies.MemberView)]
[RequireMembershipEnabled]
public class IndexModel(IMemberService memberService, MembershipDbContext context) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? SearchTerm { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? DepartmentId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? FeeCategory { get; set; }

    [BindProperty(SupportsGet = true)]
    public int CurrentPage { get; set; } = 1;

    public int TotalPages { get; set; }
    public string? StatusFilter => Status;
    public int? DepartmentIdFilter => DepartmentId;

    public bool CanManageMemberData => MemberProfileVisibilityService.IsAdministrativeStaff(User);

    public List<Member> Members { get; set; } = [];
    public List<SelectListItem> StatusOptions { get; set; } = [];
    public List<SelectListItem> DepartmentOptions { get; set; } = [];
    public List<SelectListItem> FeeCategoryOptions { get; set; } = [];

    public async Task OnGetAsync()
    {
        const int pageSize = 20;

        MemberStatus? statusFilter = Status switch
        {
            "Active" => MemberStatus.Active,
            "Passive" => MemberStatus.Passive,
            "Honorary" => MemberStatus.Honorary,
            "Former" => MemberStatus.Former,
            _ => null
        };

        Models.FeeCategory? feeCategoryFilter = FeeCategory switch
        {
            "Adult" => Models.FeeCategory.Adult,
            "Youth" => Models.FeeCategory.Youth,
            "Family" => Models.FeeCategory.Family,
            _ => null
        };

        List<Member> items;
        int totalCount;
        if (CanManageMemberData)
        {
            (items, totalCount) = await memberService.SearchAsync(
                SearchTerm, statusFilter, DepartmentId, feeCategoryFilter, CurrentPage, pageSize);
        }
        else
        {
            var viewerEmail = User.Identity?.Name;
            var viewer = string.IsNullOrWhiteSpace(viewerEmail)
                ? null
                : await memberService.GetByEmailAsync(viewerEmail);
            (items, totalCount) = await memberService.SearchVisibleAsync(
                SearchTerm,
                viewerEmail,
                viewer?.DepartmentId,
                User.IsInRole("Viewer") || User.IsInRole("Trainer"),
                CurrentPage,
                pageSize);

            foreach (var member in items)
                MemberProfileVisibilityService.RedactForViewer(member, viewer, User);
        }

        Members = items;
        TotalPages = totalCount > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 1;

        if (!CanManageMemberData)
            return;

        StatusOptions = Enum.GetValues<MemberStatus>()
            .Select(s => new SelectListItem
            {
                Value = s.ToString(),
                Text = GetGermanStatus(s),
                Selected = string.Equals(Status, s.ToString(), StringComparison.OrdinalIgnoreCase)
            })
            .ToList();

        DepartmentOptions = await context.Departments
            .Select(d => new SelectListItem
            {
                Value = d.Id.ToString(),
                Text = d.Name,
                Selected = DepartmentId.HasValue && DepartmentId.Value == d.Id
            })
            .ToListAsync();

        FeeCategoryOptions = Enum.GetValues<Models.FeeCategory>()
            .Select(f => new SelectListItem
            {
                Value = f.ToString(),
                Text = GetGermanFeeCategory(f),
                Selected = string.Equals(FeeCategory, f.ToString(), StringComparison.OrdinalIgnoreCase)
            })
            .ToList();
    }

    public static string GetGermanStatus(MemberStatus status) => MembershipDisplay.GetGermanStatus(status);

    public static string GetGermanFeeCategory(Models.FeeCategory category) => MembershipDisplay.GetGermanFeeCategory(category);
}