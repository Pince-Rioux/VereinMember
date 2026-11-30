# VereinMember — Operations & Release Runbook

Phase 3 operational reference for hosting `VereinMember` inside `ClubSite`. Keep all real secrets, connection strings, and environment-specific URLs out of git.

---

## 1. Supported Stack & Ownership

- **Target framework:** `net8.0` (aligned with `axuno/ClubSite`; `.NET 10 LTS` upgrade tracked as `ROADMAP.md` item `1.6` once `ClubSite`/Piranha upgrades).
- **Database:** SQL Server (`Membership` schema inside the membership database; managed via EF Core migrations in `src/VereinMember/Data/Migrations/`).
- **Host integration:** `ClubSite` references `VereinMember`, configures `services.AddClubSiteMembership(configuration)`, and maps `/mitglieder-bereich` as a permanent redirect to `/Membership` in Piranha Manager.

---

## 2. Configuration & Secrets

| Key / Env Var | Owner | Purpose & Fail-Closed Behavior |
|---|---|---|
| `FeatureManagement:EnableMembership` | Host | Enables/disables the module. `[RequireMembershipEnabled]` blocks requests server-side when `false`. |
| `ConnectionStrings:MembershipDb` | Host (secret store) | Runtime SQL Server connection string for `MembershipDbContext`. |
| `MEMBERSHIP_CONNECTION_STRING` | Operator (CLI env) | Required by `DesignTimeDbContextFactory` for `dotnet ef` migrations. Fails if unset. |
| `MembershipEncryption:Key` / `MEMBERSHIP_ENCRYPTION_KEY` | Host (secret store) | Base64-encoded 32-byte (256-bit) AES-256-GCM key for `BankIban` and `BankBic` encryption. Startup **fails closed** if missing or invalid. |
| `MembershipMail` | Host | `Mode` must explicitly be `File`, `Smtp`, or `Log`. `File` captures `.eml` files; `Log` deliberately reports invitations as unconfirmed, not delivered. `Smtp` requires `Smtp:Server`, `Security=StartTls` or `SslOnConnect`, `VerifyServerCertificate=true`, `AllowInsecure=false`. Missing or invalid modes and insecure SMTP settings fail startup. |
| `MembershipPurge` | Host | Retention/purge settings (`Enabled`, `DryRun`, retention window). Keep `Enabled=false` or `DryRun=true` until club retention sign-off (`ROADMAP.md` 3.2). |
| `ClubMembership:PublicBaseUrl` | Host | Trusted HTTPS base URL used for invitation/activation links. |

**Rule:** Never commit keys, connection strings, or `.eml` / database dumps to git.

Activation links require `ClubMembership:PublicBaseUrl`: an absolute HTTPS base URL (HTTP is permitted only for loopback testing), with no credentials, query or fragment. Request Host headers are never used as a fallback. Protect `.eml` files because they contain activation tokens.

### Invitation incident handling

Member creation and mail delivery are separate operations. On an unconfirmed invitation outcome the member remains registered: do not submit the registration again. Check the recipient's mailbox and the SMTP provider before an authorized Admin or Editor uses **Einladung erneut senden** on the member's detail page. This creates a new token and invalidates previous pending links, even if the new send later fails. A lost SMTP response may mean the first message was accepted; duplicates are possible and only the latest link should be used. No automatic retry or durable outbox is implemented, so a crash between member creation and dispatch still requires operational recovery. Resend is refused for former/erased members and existing Identity accounts; activation links are not password-reset links.

---

## 3. Roles & Access Provisioning

- `VereinMember` uses its own ASP.NET Core Identity (`MembershipUser`) in the `Membership` schema, separate from Piranha CMS admin logins.
- Role provisioning (`Admin`, `Editor`, `Viewer`, `Member`) is managed in the Membership Identity tables; staff accounts must follow least privilege (`Admin` for erasure/role-sensitive actions, `Editor`/`Viewer` for daily administration).
- Deactivated or erased members lose sign-in access.

---

## 4. Reference Data (`Department` & `MembershipFee`)

- No admin CRUD UI exists by design (`README.md`).
- Maintain via SQL (`Membership.Department`, `Membership.MembershipFee`).
- **Never delete** a fee or department referenced by `Membership.Member`; add new fee rows or rename departments to retire them without breaking historical records.
- Ensure at least one `MembershipFee` exists per category (`Adult`, `Youth`, `Family`) so self-registration works.

---

## 5. Migrations & Deployment Checklist

1. **Before deploying:**
   - Take a verified SQL backup of the membership database.
   - Verify `MembershipEncryption:Key` and ASP.NET Core DataProtection keys are backed up in the host secret store.
2. **Apply EF Core migrations** (staging first, then production with explicit approval):
   ```bash
   export MEMBERSHIP_CONNECTION_STRING="<connection-string>"
   dotnet ef database update --project src/VereinMember/VereinMember.csproj
   ```
3. **Post-deploy smoke check:**
   - Confirm `GET /Membership` returns `200`.
   - Confirm `/mitglieder-bereich` redirects to `/Membership`.
   - Confirm mail delivery / SMTP connectivity without logging activation tokens.

---

## 6. Backup, Recovery & Rollback

- **What must be backed up together:**
  1. SQL Server membership database (`Membership` schema).
  2. `MembershipEncryption:Key` (without this key, encrypted `BankIban` and `BankBic` fields cannot be decrypted; `Notes` is stored in plaintext).
  3. ASP.NET Core DataProtection key ring (cookie/antiforgery continuity).
- **Restore rehearsal (Phase 3.3 gate):**
  - Restore a synthetic backup onto an isolated SQL instance with the backed-up `MembershipEncryption:Key`.
  - Verify member counts, `AuditLog` entries, and decryption of synthetic IBAN/BIC fields.
- **Emergency rollback:**
  - Set `FeatureManagement:EnableMembership=false` to immediately disable `/Membership` endpoints server-side, or roll back the `ClubSite` release artifact and restore the pre-migration DB snapshot if a schema change must be reverted.

---

## 7. Phase 3 Verification Evidence (2026-11-22)

- **Backup / Restore rehearsal (`ROADMAP.md` 3.3, isolated SQL Server 2022):**
  - Migrated synthetic source DB (`6` migrations), seeded encrypted members + `AuditLog`, ran `BACKUP DATABASE` (`522` pages) and `RESTORE DATABASE ... WITH MOVE` into a separate DB.
  - Verified identical row counts, ciphertext at rest (`BankIban`/`BankBic`), exact plaintext decryption with the backed-up `MembershipEncryption:Key`, and fail-closed `AuthenticationTagMismatchException` with an incorrect key.
- **SQL load benchmark (`ROADMAP.md` 3.4, `1,200` synthetic members / `150` family groups):**
  - `SearchAsync(page=1, size=25)`: avg `31.6 ms`, p95 `53.6 ms`
  - `SearchAsync("Muster-07", Active)`: avg `37.4 ms`, p95 `47.4 ms`
  - `GetByIdAsync` / `GetByEmailAsync`: avg `4.2 ms` / `4.0 ms` (p95 `5.8 ms` / `6.8 ms`)
  - `LoadFamilyGroupOptionsAsync`: avg `18.3 ms`, p95 `22.4 ms`

---

## 8. v1.0 Release Candidate & Pilot Gate (`ROADMAP.md` 3.5)

Before publishing an immutable `v1.0.0` / `v1.0.0-rc.*` NuGet package or starting a staff pilot:

1. **Package & workflow alignment:**
   - The `PackageReference` for `VereinMail` in [`VereinMember.csproj`](../src/VereinMember/VereinMember.csproj) is the source of truth for the pinned dependency version. Before the pilot, verify that the pinned version is a reviewed, immutable release that includes the required mail hardening (`ROADMAP.md` 2.7).
   - Ensure the [publish workflow](../.github/workflows/publish.yml) builds in `Release`, runs `dotnet test`, and passes `inputs.version` as `-p:PackageVersion=...` so the published `.nupkg` matches the requested tag/version. For local builds without that override, see the `<Version>` property in the same project file.
2. **Pre-pilot gates:**
   - Desktop & iPhone browser acceptance on staging (`/Membership`, Piranha redirect `/verein/mitgliederbereich` → `/Membership`).
   - Club privacy/retention sign-off (`docs/DSGVO_SECURITY.md` Section 12).
   - Explicit go/no-go approval from Yves / axuno / club board before deploying behind `FeatureManagement:EnableMembership`.
