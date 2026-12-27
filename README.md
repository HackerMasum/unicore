# UniCore

**University Management System · 0.1.0-alpha**

UniCore is an institution-independent university management system built with .NET 10, .NET MAUI, ASP.NET Core and PostgreSQL. Administrators maintain academic records, teachers manage assigned courses, and students see their own academic progress in one desktop application.

Windows x64 is the validated desktop target. Other MAUI targets still need runtime testing.

[Features](#features-by-role) · [Windows setup](#windows-development-setup) · [Tests](#verification) · [Roadmap](#roadmap)

## Features by role

| Role | Available workflows |
| --- | --- |
| SuperAdmin | Manage the user directory, provision Admin, Teacher and Student accounts, and link accounts to academic records. Includes administrator workflows. |
| Admin | View institutional statistics, register and update students, manage academic records, maintain teacher profiles and course assignments, manage attendance, examinations, grading policies and result publication. |
| Teacher | View active course assignments, record and correct attendance, review reports and enter marks for eligible draft examinations. |
| Student | View a linked profile, semester courses, attendance, published results and a GPA preview. |

### How access and calculations work

- **Accounts.** Student provisioning and profile linking are atomic. A teacher account needs an active faculty link before it can access assigned courses. The API enforces permissions independently of sidebar visibility.
- **Attendance.** Teachers can access registers and reports for assigned courses. Corrections check the saved revision. Late counts as attended, and excused classes are excluded from the percentage.
- **Marks.** Teacher entry requires a sole active teaching assignment and an eligible student batch. Shared courses are excluded from teacher marks entry. Published marks are locked.
- **Student dashboard.** The API resolves the student from the signed-in account. Semester courses come from the active catalog and do not establish individual enrollment.
- **GPA preview.** Each credit-bearing course needs exactly one published result. Missing results leave the semester pending. Cumulative progress starts with semester 1 and covers consecutive complete semesters on a compatible scale. A published assessment may be non-final, so the preview is an estimate and should not be used as an official transcript.

## Architecture

UniCore follows Clean Architecture in a modular monolith. The MAUI client communicates with the API over HTTP using JSON. The API configures application services, ASP.NET Core Identity, JWT authentication and persistence through Entity Framework Core and Npgsql.

| Project | Responsibility |
| --- | --- |
| UniCore.Domain | Domain entities and business rules |
| UniCore.Application | Use cases, contracts and application services |
| UniCore.Infrastructure | Persistence, repositories and identity infrastructure |
| UniCore.Api | REST endpoints, authentication and application configuration |
| UniCore.App | Client UI, navigation, session management and API integration |
| UniCore.Domain.Tests | Domain unit tests |
| UniCore.Application.Tests | Application service unit tests |

Authentication includes refresh token rotation, sign-out, session restoration, secure client storage and rate limiting.

## Windows development setup

Use Git, the .NET 10 SDK, the MAUI Windows workload, a compatible Windows SDK and PostgreSQL with its command-line tools. The development checkpoint used PostgreSQL 17. Run the examples in PowerShell.

### 1. Get the source

```powershell
git clone https://github.com/HackerMasum/unicore.git UniCore
Set-Location .\UniCore
dotnet --list-sdks
dotnet workload list
dotnet tool restore
```

If the Windows MAUI workload is missing, install it with `dotnet workload install maui-windows`. For an existing checkout, inspect `git status --short --branch` before updating. Preserve local work and use `git pull --ff-only` on a clean tracking branch.

### 2. Configure local secrets

Create a dedicated development database and role, or use an existing authorized instance. Keep working settings on existing installations. The API retains the original connection string key for compatibility.

| .NET User Secrets key | Value |
| --- | --- |
| `ConnectionStrings:ShECUms` | `Host=127.0.0.1;Port=5432;Database=YOUR_DATABASE;Username=YOUR_ROLE;Password=YOUR_PASSWORD` |
| `Jwt:SigningKey` | A fresh, cryptographically random signing key for this development environment |

In Visual Studio, right-click **UniCore.Api** and choose **Manage User Secrets**. Save both keys in the local JSON object. Replace placeholders locally. Keep passwords, signing keys, tokens and database archives out of Git. A clone does not include database records or local secrets.

### 3. Prepare the database

Choose one path for the target database.

**Fresh database.** Confirm the connection points to an empty development database. Review the existing migrations and apply them.

```powershell
dotnet ef migrations list --project src/UniCore.Infrastructure --startup-project src/UniCore.Api
dotnet ef database update --project src/UniCore.Infrastructure --startup-project src/UniCore.Api
```

For the first SuperAdmin, supply `SHEC_BOOTSTRAP_EMAIL`, `SHEC_BOOTSTRAP_NAME` and `SHEC_BOOTSTRAP_PASSWORD` in the current process environment. Run the development bootstrap once and clear the temporary variables.

```powershell
try {
    dotnet run --project src/UniCore.Api --launch-profile http -- --bootstrap-admin=true
} finally {
    Remove-Item Env:SHEC_BOOTSTRAP_EMAIL, Env:SHEC_BOOTSTRAP_NAME, Env:SHEC_BOOTSTRAP_PASSWORD -ErrorAction SilentlyContinue
}
```

**Moving an existing installation.** Use an authorized backup on a trusted machine. Prefer synthetic data on shared devices. For a PostgreSQL custom archive, compare its SHA-256 hash with the source copy and inspect the archive before restoring.

```powershell
$archive = Read-Host 'Path to the PostgreSQL backup'
Get-FileHash -LiteralPath $archive -Algorithm SHA256
pg_restore --list $archive
```

Restore into a **separate empty database** using pgAdmin or `pg_restore`. When restoring under a different local role, review ownership and privileges. Do not run migrations or bootstrap an administrator before restoring. Check the restored migration history against `dotnet ef migrations list`, review any pending changes and verify existing accounts after startup. An archive read check alone does not prove a successful restore.

### 4. Build and start the API

```powershell
dotnet build src/UniCore.Api -c Release
dotnet run --project src/UniCore.Api -c Release --no-build --launch-profile http --urls http://127.0.0.1:5080
```

Keep that terminal open. In a second PowerShell window at the repository root, check both endpoints. Each should return `Healthy`.

```powershell
Invoke-RestMethod http://127.0.0.1:5080/health
Invoke-RestMethod http://127.0.0.1:5080/health/database
```

### 5. Build and launch the Windows client

```powershell
$target = 'net10.0-windows10.0.19041.0'
dotnet build src/UniCore.App/UniCore.App.csproj -c Release -f $target `
    "-p:TargetFrameworks=$target" -p:RuntimeIdentifier=win-x64 -p:UseMonoRuntime=false
if ($LASTEXITCODE -ne 0) { throw 'Windows build failed.' }

$dir = Join-Path (Get-Location) "src\UniCore.App\bin\Release\$target\win-x64"
Start-Process "$dir\UniCore.App.exe" -WorkingDirectory $dir
```

The desktop client uses the local API at `http://127.0.0.1:5080/`. Use HTTPS for remote deployments. To stop development, sign out, close the client and press Ctrl+C in the API terminal.

## Verification

At [the 27 December 2026 checkpoint](https://github.com/HackerMasum/unicore/commit/118c37131c7ba2e42c9f8c4819b1f75743c88b12), both Release builds succeeded and **189 of 189 unit tests passed** (127 Domain and 62 Application).

```powershell
dotnet test tests/UniCore.Domain.Tests -c Release
dotnet test tests/UniCore.Application.Tests -c Release
```

GitHub Actions covers the backend build and unit tests. Windows desktop checks are separate. Local checks covered role restrictions, teacher course access, attendance corrections, marks entry and the student dashboard. The GPA tab was checked with no published results. End-to-end verification with a complete set of published grades remains open.

## Selected API routes

| Method | Endpoint | Purpose |
| --- | --- | --- |
| GET | /health | API health |
| GET | /health/database | Database health |
| POST | /api/auth/login | Authenticate user |
| POST | /api/auth/refresh | Refresh session |
| GET | /api/auth/me | Current user profile |
| POST | /api/auth/logout | Sign out |
| GET | /api/students/ | List students |
| GET | /api/students/{id} | Retrieve student |
| POST | /api/students/ | Create student |
| PUT | /api/students/{id} | Update student |
| DELETE | /api/students/{id} | Delete student |
| GET | /api/admin/users/ | SuperAdmin account directory |
| GET | /api/teacher/me/courses | Assigned courses |
| GET | /api/teacher/me/attendance/sessions | Scoped attendance sessions |
| GET | /api/teacher/me/exams/ | Eligible examinations |
| GET | /api/student/me/dashboard | Linked profile, catalog courses, attendance and GPA progress |
| GET | /api/student/me/results | Published results for the signed-in student |

## Roadmap

1. **Accounts and fees** — invoices, payment recording, outstanding balances and payment receipts.
2. **Academic documents** — admit cards, result PDFs and transcripts.
3. **Release preparation** — complete published-grade checks, test database restoration, refine the desktop UI and verify installation on a clean Windows machine.

Longer-term work includes individual course enrollment, institution branding, notices, library management and additional platform validation.
