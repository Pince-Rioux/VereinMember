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
- `MembershipCard:SigningPrivateKey` for a persistent base64-encoded PKCS#8
  P-256 private key. Store it separately from the bank-encryption key in the
  deployment secret store. If unset, profile cards are unavailable and the
  Admin verifier page reports that signing is not configured.
- `MembershipMail:Mode` must explicitly be `File`, `Smtp`, or `Log`.
  `Smtp` requires a server, verified TLS (`StartTls` or `SslOnConnect`), and
  `AllowInsecure=false`. `File` writes `.eml` files; `Log` does not deliver mail
  and reports invitations as unconfirmed.
- `MembershipPurge` is opt-in. Keep purge disabled or in dry-run until retention
  requirements are approved.

The design-time EF Core factory requires `MEMBERSHIP_CONNECTION_STRING`.
Legacy `ClubMembership:*`, `ClubMembershipDb`, and `VolleyballClub` settings
remain accepted for compatibility; use the generic names for new deployments.

### Membership card signing and offline verification

Generate a P-256 key pair outside the application and store the base64 PKCS#8
private key as `MembershipCard__SigningPrivateKey` in the host's secret store:

```bash
openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out membership-card-key.pem
openssl pkcs8 -topk8 -nocrypt -in membership-card-key.pem -outform DER | base64 -w0
```

Never commit the private key or use the bank-encryption key for signing. Keep
the same private key across deployments and backups. An Admin downloads the
standalone HTML verifier from `/Membership/CardVerifier`; it contains only the
public key and has no external dependencies. Give staff a trusted copy before
they need to verify cards offline. Staff can scan using the verifier camera
where supported, or paste text from an offline QR scanner.

Replacing the signing key changes the public key in newly downloaded verifiers;
previous cards will no longer validate with those verifiers. Plan key rotation
with card reissue and verifier redistribution. A card's offline signature
confirms the club-issued details and its expiry, not real-time membership status.

## Accounts and invitation recovery

Membership accounts and roles are stored by the library in its own ASP.NET Core
Identity tables in the `Membership` schema, independently from the host's
Identity or CMS accounts. The host configures the authentication cookie and
must provision role assignments with least privilege. Admin bootstrap creates
only the `Admin` role if it does not already exist; it does not provision other roles.

### Provision the first Admin

Apply the schema migrations first. During one controlled startup of a single
host instance, set `Membership__BootstrapAdmin__Enabled=true`, configure an
unused `Membership__BootstrapAdmin__Email`, and provide a unique initial
password through the host's secret store (`Membership__BootstrapAdmin__InitialPassword`).
The password must meet the membership Identity policy. The bootstrap is disabled
by default and makes no changes if an Admin already exists. If a non-admin account
already owns the email or username, it fails without elevating that account.
The new user, password-change requirement, and role assignment are committed
as one database transaction. After successful provisioning, disable bootstrap
and remove the initial-password secret from the deployment. On first sign-in the
new Admin must choose a different password before using the membership pages.
A session created with the initial password does not carry role claims.

### Invitation recovery

Member creation and mail delivery are separate operations. If an invitation is
unconfirmed, the member remains registered; do not submit registration again.
Check the recipient and mail transport before an authorized Admin or Editor
resends the invitation. Resending creates a new token and invalidates earlier
pending links. A lost SMTP response can produce duplicate messages; only the
latest link is valid. There is no automatic retry or durable outbox. Activation
links are not password-reset links.

## Self-service password reset

Members and Admins can request a password-reset link from the membership login
page. The response is the same whether an eligible account exists or the email
could not be delivered; do not use the request endpoint to confirm account
registration. Reset tokens use ASP.NET Core Identity's Data Protection token
provider (one-day lifetime by default) and are single-use after a successful
password change. Reset links are sent only to existing accounts that already
have a password; unactivated accounts must use their registration invitation.

Keep the Data Protection key ring persistent and shared by every host instance.
Losing or isolating these keys invalidates outstanding reset tokens. Configure
`Membership:PublicBaseUrl` to the canonical HTTPS origin so reset links are not
built from an untrusted request Host header. Treat reset-link emails and URLs as
credentials: do not log, forward, or expose them.

## Reference data

There is no admin CRUD UI for `Department` or `MembershipFee`. Provision them
through a separate, host-owned seed step after applying the schema migrations.
Use the club's approved data; the library does not seed fees or departments.
Make repeated runs safe before automating a seed. Do not delete fees or departments
referenced by members; retire them without breaking historical records.
Self-registration requires at least one fee in each category: `Adult`, `Youth`, and `Family`.

## Migration and deployment checklist

1. For an existing database, back up the membership database, its encryption key,
   and the ASP.NET Core Data Protection keys. Validate the update against an
   isolated database before applying it through the host's production change process.
2. Use the same EF Core command for a new dedicated database and for updates.
   Use a deployment credential authorized to create the database (if needed)
   and apply schema changes; do not give the runtime credential schema-change
   rights. The membership app does not apply migrations on startup.
   The projects target .NET 8 and use EF Core 9. Use a `dotnet-ef` 9.x tool
   compatible with the project's EF Core packages, and ensure the .NET 8 runtime
   is installed wherever the tool runs. A successful build does not prove that
   the EF tool can start. Preflight `dotnet ef --version` and the installed
   runtimes before stopping a host or beginning a database reset.
   ```bash
   export MEMBERSHIP_CONNECTION_STRING="<deployment-connection-string>"
   dotnet ef database update --project src/VereinMember/VereinMember.csproj
   ```
   A new database receives the full migration chain; an existing database
   receives only pending migrations. Do not mix `EnsureCreated` with migrations.
   For a deliberately reset disposable database, confirm the tool reports a
   successful drop and migration before restarting the host; then verify the
   expected database and member count (`Membership.Member` is not seeded by the
   library).
3. On first installation, provision club reference data and the first Admin as
   separate steps. Ordinary upgrades do not enable the Admin bootstrap.
4. Verify `/Membership` pages, static assets under `/_content/VereinMember/`,
   authentication, and email delivery without exposing activation tokens.

Back up the database, encryption key, and Data Protection key ring together.
Without the encryption key, encrypted bank fields cannot be decrypted. Rehearse
restores against an isolated database before relying on them.
