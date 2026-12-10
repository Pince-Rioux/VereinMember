# VereinMember Operations

Operational guidance for any ASP.NET Core host of the VereinMember Razor Class
Library. Keep secrets, connection strings, activation links, `.eml` files, and
database dumps out of git.

## Configuration and secrets

Use the generic keys documented in the [hosting guide](../README.md#configuration):

- `ConnectionStrings:MembershipDb` for the runtime database.
- `Membership:Enabled` to enable or disable membership endpoints.
- `Membership:PublicBaseUrl` for the trusted public origin used in invitation
  links. It must be HTTPS, except for loopback development, and cannot include
  credentials, query, or fragment. Request `Host` headers are not used as a
  fallback.
- `MembershipEncryption:Key` or `MEMBERSHIP_ENCRYPTION_KEY` for the Base64
  32-byte AES-256-GCM key. Startup fails if the key is missing or invalid.
- `MembershipMail:Mode` must explicitly be `File`, `Smtp`, or `Log`.
  `Smtp` requires a server, verified TLS (`StartTls` or `SslOnConnect`), and
  `AllowInsecure=false`. `File` writes `.eml` files; `Log` does not deliver mail
  and reports invitations as unconfirmed.
- `MembershipPurge` is opt-in. Keep purge disabled or in dry-run until retention
  requirements are approved.

The design-time EF Core factory requires `MEMBERSHIP_CONNECTION_STRING`.
Legacy `ClubMembership:*`, `ClubMembershipDb`, and `VolleyballClub` settings
remain accepted for compatibility; use the generic names for new deployments.

## Accounts and invitation recovery

Membership accounts and roles are stored by the library in its own ASP.NET Core
Identity tables in the `Membership` schema, independently from the host's
Identity or CMS accounts. The host configures the authentication cookie and
must provision membership roles (`Admin`, `Editor`, `Viewer`, `Member`) with
least privilege.

Member creation and mail delivery are separate operations. If an invitation is
unconfirmed, the member remains registered; do not submit registration again.
Check the recipient and mail transport before an authorized Admin or Editor
resends the invitation. Resending creates a new token and invalidates earlier
pending links. A lost SMTP response can produce duplicate messages; only the
latest link is valid. There is no automatic retry or durable outbox. Activation
links are not password-reset links.

## Reference data

There is no admin CRUD UI for `Department` or `MembershipFee`. Provision them
through the host's database deployment process. When Admin bootstrap is
explicitly enabled, the library inserts initial fees only if the
`MembershipFee` table is empty: `Erwachsene` (80/year, Adult), `Jugend`
(60/year, Youth), and `Familie` (110/year, Family). Existing fee rows are never
changed. Do not delete fees or departments referenced by members; retire them
without breaking historical records. Self-registration requires at least one
fee in each category: `Adult`, `Youth`, and `Family`.

## Migration and deployment checklist

1. Back up the membership database and securely back up the encryption key and
   ASP.NET Core Data Protection keys.
2. Apply EF Core migrations before starting the host with Admin bootstrap
   enabled. Test first in a non-production environment, then follow the host's
   approved production change process:
   ```bash
   export MEMBERSHIP_CONNECTION_STRING="<connection-string>"
   dotnet ef database update --project src/VereinMember/VereinMember.csproj
   ```
3. Verify `/Membership` pages, static assets under `/_content/VereinMember/`,
   authentication, and email delivery without exposing activation tokens.

Back up the database, encryption key, and Data Protection key ring together.
Without the encryption key, encrypted bank fields cannot be decrypted. Rehearse
restores against an isolated database before relying on them.
