# VereinMember

VereinMember is a host-agnostic ASP.NET Core Razor Class Library (RCL) for
membership registration, profiles, family groups, administration, and email
invitations. It can be integrated into any ASP.NET Core site; ClubSite is one
optional host.

## Project Status

The library targets .NET 8 and is built and tested independently of its hosting
site. It does not include a standalone executable web application.

## Structure

```
VereinMember/
├── VereinMember.slnx       # Solution with module and test projects
├── Directory.Build.props   # Shared .NET project configuration
├── .editorconfig          # Shared C# formatting rules
├── .gitattributes         # Line-ending and diff configuration
├── docs/                   # OKR, use cases, architecture, security, operations
│   ├── OKR.md
│   ├── USE_CASES.md
│   ├── ARCHITECTURE.md
│   ├── DSGVO_SECURITY.md
│   ├── INVITE_FLOW.md
│   └── OPERATIONS.md
├── src/
│   └── VereinMember/   # Razor Class Library
│       ├── Areas/Membership/  # Pages, ViewModels (InputModels)
│       ├── Data/              # DbContext, configurations, migrations
│       ├── Models/            # Domain entities
│       ├── Services/          # Business logic interfaces + implementations
│       └── Extensions/        # DI registration helpers
└── tests/
    ├── VereinMember.Tests/    # Unit, service, SQL projection & HTTP tests
    └── VereinMember.E2ETests/ # Playwright tests with an independent minimal host
```

## Building

The projects target **.NET 8**. Use **.NET SDK 10 or newer** for the standard
`.slnx` solution build.

```bash
dotnet restore VereinMember.slnx
dotnet build VereinMember.slnx --no-restore --configuration Release

# Install the browser once before running the complete test suite
pwsh tests/VereinMember.E2ETests/bin/Release/net8.0/playwright.ps1 install chromium
dotnet test VereinMember.slnx --no-build --configuration Release --verbosity minimal
```

The unit test project includes SQL Server integration tests for migrations and
encrypted member persistence. CI runs them against an ephemeral SQL Server
service. To run them locally, set
`VEREINMEMBER_SQLSERVER_TEST_CONNECTION_STRING` to a loopback SQL Server
connection with permission to create databases. The tests create and drop a
uniquely named temporary database; they are skipped when the variable is unset.

## Hosting

Add a project or package reference, configure an authentication cookie for the
library's Identity sign-in, register Razor Pages and the library services, then
map Razor Pages in the host:

```csharp
builder.Services
    .AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.ConfigureApplicationCookie(options =>
    options.LoginPath = "/Membership/Login");
builder.Services
    .AddRazorPages()
    .AddApplicationPart(typeof(VereinMember.AppModule).Assembly);
builder.Services.AddVereinMember(builder.Configuration);

var app = builder.Build();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
```

Import `Microsoft.AspNetCore.Identity` and `VereinMember.Extensions` for the
registration calls above.

The host must configure authentication and authorization. VereinMember uses its
own ASP.NET Core Identity store (`MembershipUser`); it does not depend on the
host's Identity database, Piranha, or ClubSite services.

### Layout and styles

Membership pages use the library's default layout and responsive stylesheet
from `_content/VereinMember/css/membership.css`. To use a host-owned layout,
configure its Razor path:

```json
{
  "MembershipUi": {
    "LayoutPath": "/Pages/_Layout.cshtml"
  }
}
```

The default is
`/Areas/Membership/Pages/Shared/_Layout.cshtml`. A host can also configure
`MembershipUiOptions.LayoutPath` in dependency injection. Custom layouts should
render the optional `script` section used by membership pages. Replacing the
layout also replaces its stylesheet link; include
`/_content/VereinMember/css/membership.css` in a custom layout to reuse the
library styles.

### ClubSite example

ClubSite can host the same RCL by referencing it and calling
`AddVereinMember(configuration)` from its service registration. ClubSite-specific
layouts, authentication, and URL redirects remain host choices; none are
required by the library.

## Configuration

| Key | Purpose |
|---|---|
| `ConnectionStrings:MembershipDb` | SQL Server connection string for the membership database. |
| `Membership:Enabled` | Enables membership endpoints; defaults to `false` when omitted. |
| `Membership:PublicBaseUrl` | Trusted HTTPS origin used to build invitation/activation links. HTTP is accepted only for loopback development. |
| `MembershipEncryption:Key` or `MEMBERSHIP_ENCRYPTION_KEY` | Base64-encoded 32-byte AES-256-GCM key. Startup fails if missing or invalid. |
| `MembershipCard:SigningPrivateKey` | Optional base64-encoded PKCS#8 P-256 private key for signed membership cards. Keep this key persistent and in a secret store; without it cards and offline verifiers are unavailable. |
| `MembershipMail:Mode` | Required `File`, `Smtp`, or `Log` delivery mode. SMTP requires verified TLS settings. |
| `MembershipUi:LayoutPath` | Optional host layout path; defaults to the RCL layout. |

`MEMBERSHIP_CONNECTION_STRING` is used by the design-time EF Core factory.
`ClubMembership:Enabled`, `ClubMembership:PublicBaseUrl`,
`ConnectionStrings:ClubMembershipDb`, and `ConnectionStrings:VolleyballClub`
remain supported as deprecated aliases. Prefer the generic names above for new
hosts.

## Reference Data (Departments and Fees)

`Department` and `MembershipFee` are **reference data without admin UI**. There are no CRUD pages for them by design: they change rarely, and deleting a fee that members already reference would corrupt those records.

Maintain them with SQL against the membership database:

- Provision reference data through the hosting site's database deployment process.
- Tables: `Membership.Department`, `Membership.MembershipFee`

### Rules to follow

1. **Add a fee, do not rename its meaning.** Members store `MembershipFeeId`; changing the row keeps history consistent, inserting a new row for a new year keeps old members on the old amount.
2. **Never delete a fee that is referenced.** Check first:
   ```sql
   SELECT COUNT(*) FROM Membership.Member WHERE MembershipFeeId = <id>;
   ```
   Retire a fee by leaving it in place; the registration form lists every row.
3. **Registration requires at least one fee per category** (`Adult`, `Youth`, `Family`). A missing category breaks self-registration with "Bitte wählen Sie eine Beitragsgruppe".
4. **Departments are optional** on a member (`DepartmentId` is nullable). Removing a department referenced by members leaves a dangling id, so deactivate by renaming instead of deleting.

After changing reference data, no application restart is required — the forms read the tables on each request.

## Registration declarations

Self-registration requires a valid IBAN and separate confirmation of the
membership/data declaration and the SEPA direct-debit mandate. The main member's
record stores both consent timestamps and text versions; family members use the
main applicant's payment mandate.

## Membership cards

Active members can print an individual card from their profile; family profiles
show cards for each active family member. Each card includes the member's name
and existing member number, plus a signed QR code valid from January 1 through
December 31 of its issue year. The QR's centered, two-line mark shows the
valid-through year above `VCN`. The QR
contains no contact, address, bank, or birth-date information.

An Admin can download the standalone verifier from
`/Membership/CardVerifier`. Save and distribute it through a trusted channel
before offline use; it verifies the card's P-256 signature and expiry without
network access. If a member's status changes, an already-issued card remains
valid until its printed expiry, as agreed for offline verification.

The displayed wording in `Areas/Membership/Pages/Register.cshtml` and the version
constants in `Register.cshtml.cs` must change together. Do not rewrite the meaning
of an existing version silently: add a new version when the legal text changes.
The migration `AddRegistrationConsents` adds the corresponding storage.

## Tech Stack

- .NET 8 + ASP.NET Core
- Entity Framework Core 9 + SQL Server
- Razor Pages (Areas/Membership)
- ASP.NET Core Identity (independent membership accounts)
- xUnit + WebApplicationFactory (testing)
- Playwright for .NET (browser integration tests)

The [browser integration tests](tests/VereinMember.E2ETests/README.md) exercise
the library's Razor Pages through an independent ASP.NET Core test host, using
SQLite and local `.eml` delivery.

## License

MIT