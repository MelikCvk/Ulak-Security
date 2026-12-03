# Ulak Security Review

Scope: static source review and hardening of the independent `Ulak-Security` working copy. The original `Ulak` repository was not modified.

## Implemented security controls

### Identity and account lifecycle
- Removed the hard-coded administrator and demo-user accounts/passwords from automatic seeding.
- Automatically deactivates the 19 exact legacy accounts created by the previous seeder, including `admin@ulak.com`, and removes their roles while preserving their existing messages.
- Required confirmed email before sign-in.
- Added a one-time, explicit first-administrator provisioning command using environment variables; it refuses to overwrite an existing account.
- Added a confirmation-resend flow with generic responses to reduce account enumeration.
- Changed email confirmation so a GET link preview does not mutate account state; confirmation requires an antiforgery-protected POST.
- Uses a configured canonical HTTPS `PublicBaseUrl` for confirmation and password-reset links, not the incoming Host header.
- Preserves Identity security-stamp validation and checks active-account status on authenticated requests.
- Shortened the security-stamp validation interval to one minute.
- Prevents administrators from deactivating or demoting the last active administrator and revokes sessions after admin role/status changes.
- Added per-IP fixed-window throttling to login, registration, password recovery, confirmation, and resend POST endpoints, plus message and profile upload endpoints.

### Files and content
- Validates file signatures against allowed extensions.
- Checks Office Open XML archive structure, archive entry count, uncompressed size, and traversal-style paths.
- Rejects invalid UTF-8 text and oversized files.
- Validates JPEG/PNG/GIF signatures and dimensions from bounded headers without invoking a third-party image decoder.
- Stores message attachments outside the web root, assigns server-generated storage names, sanitizes display names, and forces binary downloads.
- Sanitizes stored message HTML both when saving and immediately before rendering in message detail and compose views, protecting legacy and reply content from stored XSS.
- Constrains attachment file paths to the storage directory.
- Added 20 automated tests covering file-signature mismatch, PDF validation, unsupported extensions, ZIP path traversal, size limits, image header/dimension validation, HTML/XSS sanitization, plain-text extraction, message ownership, attachment access, draft privacy, and admin-role enforcement.

### Application and deployment
- Added security headers, an explicit production host allowlist, and a restrictive Content-Security-Policy compatible with the current UI.
- Moved Bootstrap and jQuery assets to local project assets; removed external Google Fonts dependencies.
- Keeps production database migrations out of application startup. Development migrations remain automatic.
- Removed local database and SMTP defaults from base appsettings; production now requires external configuration. Updated the vulnerable Pkcs dependency and removed the ImageSharp package after CI identified both its decoder advisories and its new license gate.
- SMTP credentials are not logged; development email links are logged locally without attempting SMTP.
- Added GitHub Actions build/test checks, NuGet vulnerability scans for both web and test projects, scheduled and PR-triggered CodeQL C# analysis, weekly Dependabot updates, and OpenSSF Scorecard reporting.
- Committed NuGet lock files for both projects and enforced `dotnet restore --locked-mode` in CI and CodeQL.
- OpenSSF Scorecard measured 6.1/10 on 2026-12-01. Dependency pinning, token permissions, CI tests, vulnerability checks, and license checks each scored 10/10. Branch protection and independent code review remain unconfigured; the repository is also too new to score as maintained.
- Removed the tracked local development settings file, added a safe example template, ignored the real local settings file, and configured .NET User Secrets for development-time database configuration.
- Removed 16 public screenshots that displayed account names, email addresses, or profile imagery; updated both READMEs to remove stale seeded credentials and setup instructions.
- Added `DEPLOYMENT.md` with production setup, migration, and first-admin instructions.
- Added a SQL Server migration smoke-test job that applies migrations to a clean, ephemeral SQL Server database in CI. It uses no production database or credentials.

## Remaining production requirements

1. Configure the real SQL Server connection string, canonical HTTPS URL, and SMTP credentials in the hosting platform's secret manager.
2. Apply the reviewed database migration as a deployment step.
3. Provision the first administrator with the documented one-time command.
4. Keep GitHub Actions, CodeQL, Scorecard, and both dependency scans green; triage any new findings.
5. Configure malware scanning for uploaded files before enabling public production use. Signature checks reduce risk but are not a substitute for antivirus/content-disarm scanning.
6. Complete runtime integration tests for account lockout and email flows, reverse-proxy/TLS behavior, and backup/restore; extend authorization coverage as new endpoints are added.

## Verification limits

The latest main-branch build/test and security checks previously reported a successful Release build with zero warnings and zero errors, all 20 tests passing, and both application and test-project NuGet vulnerability scans reporting no vulnerable packages. CodeQL C# analysis and OpenSSF Scorecard completed successfully; the Scorecard measured 6.1/10 on 2026-12-01. This Scorecard security posture metric is distinct from the OpenSSF Criticality Score.

The SQL Server migration smoke test is now part of CI and will be considered verified only after its first successful run. A real SMTP delivery test, malware scan integration, live penetration test, production reverse-proxy/TLS validation, and backup/restore exercise have not been performed. The project must not be described as production-certified until these environment-dependent checks pass.
