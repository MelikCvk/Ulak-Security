# Ulak deployment and first administrator

The application targets .NET 10 and SQL Server. Production configuration is intentionally supplied outside source control.

## Local development configuration

Copy `IdentityMail.Web/appsettings.Development.example.json` to `IdentityMail.Web/appsettings.Development.json`. The copied file is ignored by Git. Keep local connection strings and credentials in .NET User Secrets rather than tracked JSON files.

The web project has a `UserSecretsId` configured. From the web project directory, set the local SQL Server connection string with:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\\SQLEXPRESS;Database=IdentityMailDb;Integrated Security=True;TrustServerCertificate=True;" --project IdentityMail.Web.csproj
```

The design-time DbContext factory also loads User Secrets when `ASPNETCORE_ENVIRONMENT=Development`, so Entity Framework commands can use the same local connection string.

## Required production configuration

Set these environment variables in the hosting platform's secret/configuration manager:

- `ASPNETCORE_ENVIRONMENT=Production`
- `ConnectionStrings__DefaultConnection`: SQL Server connection string with a dedicated least-privilege application identity
- `PublicBaseUrl`: the canonical public HTTPS origin, for example `https://mail.example.com`
- `AllowedHosts`: the exact public hostname, for example `mail.example.com` (semicolon-separated for multiple hosts; never `*`)
- `EmailSettings__SmtpServer`
- `EmailSettings__Port` (normally 587 with STARTTLS)
- `EmailSettings__SenderName`
- `EmailSettings__SenderEmail`
- `EmailSettings__Password`: SMTP credential stored as a secret, never committed to Git

The application refuses to start in production if the public HTTPS URL, host allowlist, or SMTP settings are missing. Do not use the development SQL Express connection string in production.

At startup, the application deactivates the 19 known legacy demo accounts created by the old seeder (including `admin@ulak.com`) and removes their roles. Their messages and history are preserved. Create a new administrator using the one-time command below.

## Database deployment

Production startup does not run migrations. Apply reviewed migrations as a deployment step, before starting the new application version.

From the repository root:

```bash
dotnet tool install --global dotnet-ef --version 10.0.10
```

Set `ConnectionStrings__DefaultConnection` in the deployment environment, then run:

```bash
dotnet ef database update --project IdentityMail.Web/IdentityMail.Web.csproj --startup-project IdentityMail.Web/IdentityMail.Web.csproj
```

The design-time factory loads `appsettings.json`, optional `appsettings.Development.json`, and environment variables. For production, supply the connection string through the environment.

## Create the first administrator

This is an explicit one-time operation. Do not place the password in command-line arguments, source files, or shell history.

Set the following environment variables through the deployment secret manager or a protected interactive shell:

- `ULAK_ADMIN_EMAIL`
- `ULAK_ADMIN_PASSWORD` (at least 16 characters and must satisfy the Identity password policy)

Then run:

```bash
dotnet run --project IdentityMail.Web/IdentityMail.Web.csproj -- --create-admin
```

The command refuses to overwrite an existing account, creates one confirmed administrator, and removes the temporary user if role assignment fails. Remove `ULAK_ADMIN_PASSWORD` from the process environment immediately after it completes. Do not leave the admin password in a persistent deployment variable.

The command first initializes required roles. In production, database migrations must already have been applied.

## Local development

The HTTPS launch profile uses `https://localhost:7116`. Development settings hold the local SQL Express connection string. Development email is written to the application log; no SMTP delivery is attempted.

## CI and tests

GitHub Actions restores and builds the solution, runs the unit and integration test suite, checks vulnerable NuGet dependencies in both the web and test projects, and runs CodeQL analysis for C#. A separate CI job starts an ephemeral SQL Server Developer instance and applies all Entity Framework migrations to a fresh database on pull requests and main-branch pushes. This verifies migration compatibility against SQL Server without using production credentials or data. CodeQL runs on pull requests and weekly. Dependency update PRs are scheduled weekly through Dependabot.

## Operational safeguards

- Terminate TLS at a trusted reverse proxy/load balancer and configure forwarded headers only for known proxy addresses if the deployment requires them.
- Keep `App_Data` and profile uploads on persistent storage with restricted filesystem permissions and backups.
- Restrict database permissions to the application schema.
- Monitor authentication throttling, SMTP delivery failures, and application errors.
- Add malware scanning before allowing untrusted attachments in a public production service. The current application validates file types and structure but does not perform antivirus scanning.
- Run the application under a non-administrator OS identity.
