# VereinMember — OKRs

> Project tracking, refreshed 2026-12-15. For current host and library integration
> requirements, see the [README](../README.md) and
> [architecture guide](ARCHITECTURE.md).

## Objective 1: Launch a production-ready member management system Phase1

**Owner:** ClubSite development team
**Timeframe:** Phase 1 (completed)

| Key Result | Measure | Target | Status |
|---|---|---|---|
| KR 1.1 | Core entities defined (Member, Department, MembershipFee, FamilyGroup) | 4 entities with full relationships including guardian and family linking | ✅ Done |
| KR 1.2 | MembershipDbContext with own DB schema | EF Core migrations runnable, isolated from Piranha schema | ✅ Done |
| KR 1.3 | Admin CRUD pages for Member, Department, Fee, FamilyGroup | All CRUD operations work via Razor Pages in Membership Area. **Family members are added inline when FeeCategory = Family** (no separate FamilyGroup CRUD required for standard workflows) | ✅ Member pages done. Department + Fee maintained as reference data via SQL. Family inline UI + JoinedAt field + validation error display |
| KR 1.4 | Youth-guardian validation enforced | Creating a Youth member without guardian = validation error | ✅ Done |
| KR 1.5 | Family group linking functional | Members can be grouped into families, minimum 2 per group | ✅ Done (service validation + min-2 check) |
| KR 1.6 | Razor Class Library integrated into ClubSite solution | Build and automated tests pass | ✅ Unit and browser E2E test projects are in place; latest merged change passed GitHub Actions. |
| KR 1.7 | Documentation complete (OKR, use cases, architecture, security) | 4 docs created, reviewed, in repo | ✅ Done |
| KR 1.8 | **Admin Invite-Flow** | Admin can create member(s) and send Magic-Link via email so the new member sets their own password. No admin password handling needed. | ✅ Done. Invitation created + email sent (plain-text German template) via ClubSite's MailKit/SMTP infrastructure on admin Create. |
| KR 1.9 | **Family inline anlage beim Create** | When FeeCategory = Family, the Create form shows inline sub-member rows (name, email, birthdate, join date). FamilyGroup is created automatically on submit. Invitations sent to all sub-members. | ✅ Done. Validation errors shown inline. Invitations sent for all family members. |
| KR 1.10 | **Login/Logout UI** | Login page, logout, password-reset via RCL's own Identity (`SignInManager<MembershipUser>`). Available to all member types. | ✅ Done. Role-aware redirect: admin → Members, member → Profile. |
| KR 1.11 | **Profile editing** | Member can update their own personal info, address, contact data (except identity-critical and admin-controlled fields). Available after login. | ✅ Done. Profile page with OnPostAsync update via memberService.UpdateOwnProfileAsync. |

## Objective 2: Member data protected to the highest security and DSGVO standards

| Key Result | Measure | Target | Status |
|---|---|---|---|---|
| KR 2.1 | Data minimization enforced | Only required fields stored; configurable field sets | ✅ Done |
| KR 2.2 | Purpose limitation documented per field | Field-level annotation in data dictionary | ✅ Done |
| KR 2.3 | Retention and deletion policy defined | Documented policy, soft-delete, and scheduled purge | 🟡 Daily purge service is implemented, opt-in and dry-run by default; club retention-policy sign-off remains pending. |
| KR 2.4 | Access control: role-based authorization | Minimum 3 roles (Admin, Editor, Viewer) enforced on all endpoints | ✅ Done (4 policies, 14 `[Authorize]` attributes applied) |
| KR 2.5 | DSGVO data export & erasure | Member JSON export and erasure operations | ✅ Admin member details supports JSON export and erasure; erasure redacts personal data from audit snapshots. |
| KR 2.6 | Encryption at rest (SQL Server TDE or column-level) | Documented and verified | ✅ IBAN/BIC use AES-256-GCM with a required, externally configured persistent key; SQL Server TDE remains host-managed. |
| KR 2.7 | Audit log for all member data mutations | Every create/update/delete logged with timestamp, user, field diff | ✅ Done |
| KR 2.8 | Guardian relationship data handled per DSGVO Art. 32 | Guardian links are audited; family group data protected by same retention policy | ✅ Done |
| KR 2.9 | Member-controlled profile visibility | Each configurable personal profile field can be shown to everyone, the member's team, trainers, or only the member; defaults are private and non-admin views enforce the choice | ✅ Implemented with secure defaults, audited updates, and role/team-aware filtering. First and last name are not configurable; Admin and Editor workflows remain available. Visibility does not grant contact or image-use consent. |

## Objective 3: Architecture enables future extraction or independent deployment

| Key Result | Measure | Target | Status |
|---|---|---|---|
| KR 3.1 | Membership is a standalone Razor Class Library | Can be built and tested without ClubSite host project | ✅ Done |
| KR 3.2 | All business logic behind service interfaces | Every controller/page depends on interface, not concrete | ✅ Done |
| KR 3.3 | Own DbContext in own DB schema | Zero table name collisions with Piranha | ✅ Done |

## Objective 4: Maintainable, tested codebase

| Key Result | Measure | Target | Status |
|---|---|---|---|
| KR 4.1 | Unit test coverage for all service methods | ≥ 80% line coverage on Services/ | ✅ 88.79% line coverage (983/1,107) in the local service suite; the 80% Coverlet threshold is configured. 165 tests passed; 2 SQL Server-only tests were skipped locally. |
| KR 4.2 | SQL Server integration tests | Migrations and encrypted member persistence run against SQL Server | ✅ Migration and encrypted member persistence tests pass against SQL Server in CI. |
| KR 4.3 | Razor Pages integration coverage | Critical membership workflows exercised through the E2E host | ✅ 75.63% PageModel line coverage (779/1,030); all 12 browser tests passed, covering core registration, administration, invitation, export, and family flows. Generated Razor markup is excluded; no PageModel threshold is set. |
| KR 4.4 | CI pipeline build + test passes | GitHub Actions build and test workflow succeeds | ✅ Latest merged change passed GitHub Actions on 2026-12-15. |

## Objective 5: Public self-service registration (no admin intervention needed)

**Owner:** ClubSite development team
**Timeframe:** Completed

| Key Result | Measure | Status |
|---|---|---|
| KR 5.1 | **Public registration** — Visitor goes to `/Membership/Register`, picks fee category (Adult/Youth/Family), adds family members inline if Family, submits, receives an invitation email, and sets a password. | ✅ Implemented; member records are created as Active and invitation delivery is attempted. |
| KR 5.2 | **Admin can override** — Admin can edit, deactivate, or manually create any member. | ✅ Admin member management pages support create, edit, and deactivation. |
| KR 5.3 | **Self-service family extension** — Logged-in member can add additional family members to their own FamilyGroup; new members receive invitations. | ✅ Implemented in the member profile flow. |

---

*Status refreshed 2026-12-18 from the current implementation and local coverage runs. Governance decisions and unmeasured coverage targets remain explicitly open.*