# Ulak Security Review

Scope: static source review and hardening of the independent `Ulak-Security` working copy. The original `Ulak` repository was not modified.

## Implemented on `security/hardening`

### Identity and account lifecycle
- Removed the hard-coded administrator and demo-user accounts/passwords from automatic seeding.
- Required confirmed email before sign-in.
- Added a one-time, explicit first-administrator provisioning command using environment variables; it refuses to overwrite an existing account.
- Added a confirmation-resend flow with generic responses to reduce account enumeration.
- Changed email confirmation so a GET link preview does not mutate account state; confirmation requires an antiforgery-protected POST.
- Uses a configured canonical HTTPS `PublicBaseUrl` for confirmation and password-reset links, not the incoming Host header.
- Preserves Identity security-stamp validation and checks active-account status on authenticated requests.
- Shortened the security-stamp validation interval to one minute.
- Prevents administrators from deactivating or demoting the last active administrator and revokes sessions after admin role/status changes.
- Added per-IP fixed-window throttling to login, registration, password recovery, confirmation, and resend POST endpoints.

### Files and content
- Validates file signatures against allowed extensions.
- Checks Office Open XML archive structure, archive entry count, uncompressed size, and traversal-style paths.
- Rejects invalid UTF-8 text and oversized files.
- Validates JPEG/PNG/GIF signatures and dimensions from bounded headers without invoking a third-party image decoder.
- Stores message attachments outside the web root, assigns server-generated storage names, sanitizes display names, and forces binary downloads.
- Constrains attachment file paths to the storage directory.
- Added unit tests for file-signature mismatch, PDF validation, unsupported extensions, ZIP path traversal, and size limits.

### Application and deployment
- Added security headers, an explicit production host allowlist, and a restrictive Content-Security-Policy compatible with the current UI.
- Moved Bootstrap and jQuery assets to local project assets; removed external Google Fonts dependencies.
- Keeps production database migrations out of application startup. Development migrations remain automatic.
- Removed local database and SMTP defaults from base appsettings; production now requires external configuration. Updated the vulnerable Pkcs dependency and removed the ImageSharp package after CI identified both its decoder advisories and its new license gate.
- SMTP credentials are not logged; development email links are logged locally without attempting SMTP.
- Added GitHub Actions build/test/dependency checks and weekly Dependabot updates.
- Added `DEPLOYMENT.md` with production setup, migration, and first-admin instructions.

## Remaining production requirements

1. Configure the real SQL Server connection string, canonical HTTPS URL, and SMTP credentials in the hosting platform's secret manager.
2. Apply the reviewed database migration as a deployment step.
3. Provision the first administrator with the documented one-time command.
4. Run the GitHub Actions workflow and resolve any build, test, or dependency findings.
5. Configure malware scanning for uploaded files before enabling public production use. Signature checks reduce risk but are not a substitute for antivirus/content-disarm scanning.
6. Complete runtime integration tests for authorization/IDOR, account lockout and email flows, reverse-proxy/TLS behavior, and backup/restore.

## Verification limits

The source files and repository configuration were re-fetched and checked after edits. The .NET SDK is not installed in the current execution environment, so a local `dotnet build`, `dotnet test`, SQL Server migration, SMTP delivery test, and live penetration test could not be run here. The GitHub Actions workflow is configured to run those build/test checks after push. This branch must not be described as production-certified until CI and the deployment checks pass.
