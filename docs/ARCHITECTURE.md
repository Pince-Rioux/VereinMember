# VereinMember Architecture

VereinMember is an ASP.NET Core Razor Class Library (RCL). It contributes a
Razor Pages area, membership domain and persistence, ASP.NET Core Identity
accounts, and invitation email delivery to a host application. It is not an
executable web application and has no ClubSite or Piranha dependency.

## Components

- `Areas/Membership/Pages` contains registration, authentication, member
  self-service, and administration pages.
- `Data/MembershipDbContext` owns membership entities, Identity tables, and
  EF Core migrations in the `Membership` schema.
- `Services` contains membership, family, audit, invitation, encryption, and
  account operations.
- `Extensions/ServiceCollectionExtensions.AddVereinMember` validates
  configuration and registers the database context, independent membership
  Identity, services, mail sender, authorization policies, and optional purge
  service.
- `wwwroot` contains RCL static web assets served under
  `/_content/VereinMember/`.

## Host responsibilities

The host references the RCL, registers its Razor Pages application part and
calls `AddVereinMember`, configures an ASP.NET Core authentication scheme,
then enables static files, authentication, authorization, and Razor Pages
endpoints. See the [hosting guide](../README.md#hosting).

VereinMember uses its own `MembershipUser` store and configured
`MembershipMail` sender. It does not reuse host CMS Identity or host email
services. The host supplies the database connection, secrets, and application
authentication/cookie policy.

## Layout

Membership pages use `Areas/Membership/Pages/Shared/_Layout.cshtml` and the
library stylesheet by default. Hosts can choose another Razor layout through
`MembershipUi:LayoutPath` or `MembershipUiOptions.LayoutPath`; the layout must
render the optional `script` section. RCL assets should be referenced through
`/_content/VereinMember/`, not host-specific paths. A custom layout replaces the
default stylesheet link, so hosts that want the library styles should include
`/_content/VereinMember/css/membership.css` themselves.

## Configuration

New hosts should use `Membership:Enabled`, `Membership:PublicBaseUrl`, and the
`MembershipDb` connection string. The former `ClubMembership:*`,
`ClubMembershipDb`, and `VolleyballClub` keys are accepted as compatibility
aliases. Encryption and email settings use the `MembershipEncryption` and
`MembershipMail` sections. See [README configuration](../README.md#configuration)
for required values and validation behavior.

## Data and authorization

`MembershipDbContext` owns membership data and the library's Identity users and
roles. Role-based policies are registered by the library; hosts must ensure
authenticated requests use the membership Identity cookie scheme if they want
the built-in pages to sign users in. Sensitive bank data is encrypted with the
configured AES-256-GCM key. Database schema changes are managed by the
library's EF Core migrations.

ClubSite is an optional ASP.NET Core host. It may add its own navigation,
redirects, or layout through the documented host configuration, but those
integrations are not required by the library.
