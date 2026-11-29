# Ulak Security Review

Scope: static review of the `Ulak-Security` working copy. The original `Ulak` repository was not modified.

## Changes applied on `security/hardening`

- Removed the documented `admin@ulak.com / Admin123!` account and fixed demo-user passwords from automatic seeding. Startup now creates only required roles and applies EF migrations.
- Required confirmed email before sign-in.
- Added secure, HttpOnly, SameSite=Lax authentication cookies.
- Revalidate the account's active status on every authenticated cookie validation, so deactivated accounts lose access.
- Added per-IP rate limiting to login, registration, and password-recovery POST endpoints (10 requests/minute).
- Enforced ownership of the selected category when saving a message.
- Prevented duplicate category names when editing.
- Clamped message-list pagination to safe bounds.
- Force attachment downloads as `application/octet-stream` rather than trusting the uploaded MIME type.
- Added runtime upload/data and local-secret paths to `.gitignore`.
- Corrected the registration success message to require email verification.

## Remaining work before production

1. **Attachment content validation:** attachment acceptance still relies mainly on extension and size. Add file-signature/content inspection, malware scanning where appropriate, and safe archive handling.
2. **Email link host validation:** confirmation and password-reset URLs are built from the incoming request host. Configure a trusted public base URL and use it instead of trusting arbitrary Host headers.
3. **Email configuration:** `appsettings.json` contains placeholder SMTP credentials. Configure real credentials through environment variables or a secret store and verify delivery end-to-end.
4. **Admin provisioning:** default admin credentials are intentionally no longer seeded. Provision the first administrator through a controlled, one-time operational process.
5. **Operational migrations:** review database migration strategy for production deployment rather than relying on application startup migrations.
6. **Security headers and CSP:** add a tested Content-Security-Policy and other response headers after checking the application's inline scripts and styles.
7. **Automated tests:** add authorization/IDOR, account lifecycle, upload validation, and rate-limit integration tests.

## Verification status

This was a source-level change set. A .NET build, database migration, SMTP delivery test, and runtime penetration test have not been executed in this environment. Do not treat this branch as production-certified until those checks pass.
