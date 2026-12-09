namespace VereinMember.Configuration;

public sealed class MembershipUiOptions
{
    public const string SectionName = "MembershipUi";
    public const string DefaultLayoutPath = "/Areas/Membership/Pages/Shared/_Layout.cshtml";

    public string LayoutPath { get; set; } = DefaultLayoutPath;
}
