# Ulak

**Ulak** is an open-source internal messaging web application built with ASP.NET Core MVC and .NET 10. It provides registered users with an organized messaging experience and administrators with tools to manage users and reported content.

[Turkish documentation](README.md) · [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [MIT License](LICENSE.txt)

[![.NET security checks](https://github.com/MelikCvk/Ulak-Security/actions/workflows/dotnet-security.yml/badge.svg)](https://github.com/MelikCvk/Ulak-Security/actions/workflows/dotnet-security.yml)
[![CodeQL](https://github.com/MelikCvk/Ulak-Security/actions/workflows/codeql.yml/badge.svg)](https://github.com/MelikCvk/Ulak-Security/actions/workflows/codeql.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/MelikCvk/Ulak-Security/badge)](https://scorecard.dev/viewer/?uri=github.com/MelikCvk/Ulak-Security)

## Features

- User registration, sign-in, email-based password recovery, and account lockout.
- Inbox, sent messages, starred messages, drafts, and trash.
- Rich-text composition with server-side HTML sanitization.
- File attachments, replies, search, and filtering.
- Per-user message state, categories, user blocking, and message reporting.
- Administrative dashboard, user management, and reported-message review.
- Responsive Bootstrap 5.3 interface with light and dark themes.

## Technology

| Area | Technology |
|---|---|
| Framework | ASP.NET Core MVC (.NET 10) |
| Language | C# |
| ORM | Entity Framework Core 10 |
| Database | Microsoft SQL Server |
| Authentication | ASP.NET Core Identity |
| Frontend | Razor Views, Bootstrap 5.3, jQuery |
| Rich text | Quill.js |
| HTML sanitization | HtmlSanitizer |
| Image validation | Bounded JPEG/PNG/GIF header and dimension checks |
| License | MIT |

## Getting started

### Prerequisites
- .NET 10 SDK
- Microsoft SQL Server or SQL Server Express
- An SMTP account for production email delivery

### Setup
1. Clone https://github.com/MelikCvk/Ulak-Security.git
2. Open the solution in Visual Studio or your preferred .NET IDE.
3. Copy `IdentityMail.Web/appsettings.Development.example.json` to `IdentityMail.Web/appsettings.Development.json`. The local file is ignored by Git.
4. Store the local SQL Server connection string in User Secrets from the web project directory:
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=IdentityMailDb;Integrated Security=True;TrustServerCertificate=True;" --project IdentityMail.Web.csproj
   ```
   Never commit credentials or real connection strings. Production database, SMTP, `PublicBaseUrl`, and `AllowedHosts` values must be supplied through environment configuration or a secret manager.
5. From the solution directory, run:

   dotnet restore

   dotnet build

6. Run `dotnet run --launch-profile https` from `IdentityMail.Web`. Development migrations are applied automatically; production migrations must be applied as a deployment step.

Production setup, migrations, and first-administrator provisioning are documented in [DEPLOYMENT.md](DEPLOYMENT.md). The application does not seed a default administrator or demo accounts.

## Testing

Run the full unit and integration test suite from the solution directory:

```bash
dotnet test MyAcademy_IdentityMailProject.slnx --configuration Release
```

The tests cover upload validation, HTML/XSS sanitization, message ownership, attachment access, draft privacy, and admin-role enforcement. GitHub Actions builds and tests both projects, scans both projects for vulnerable NuGet packages, and runs CodeQL analysis for C# on pull requests and weekly.

## Project status

Ulak is an independently maintained project. Bug reports, focused feature suggestions, documentation improvements, and code contributions are welcome. The project does not currently claim a particular number of users, external contributors, or production deployments.

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) before opening an issue or pull request.

## Security

Read [SECURITY.md](SECURITY.md) for responsible vulnerability reporting.

## License

Ulak is licensed under the [MIT License](LICENSE.txt).
