# ORLrepair — AutoService Management System

Estonian-language auto workshop website and management system built with **ASP.NET Core 10, MVC, Web API, Entity Framework Core, SQL Server and a Worker service**.

## Start the website

Run two startup projects in Visual Studio:
- **AutoService** — backend on `https://localhost:7146`
- **AutoService.MVC** — ORLrepair website on `https://localhost:7021`

The website opens **publicly without login**. It has Avaleht, Teenused, Tehtud tööd, Meist and Broneeri aeg. Register/login is required only to submit a booking or to enter personal dashboards.

The photo assets on marketing pages are remote illustrative images; actual customer project photos are not published. No real workshop address or contact phone is claimed.

## Database and migrations

The API uses SQL Server LocalDB by default:
`Server=(localdb)\\MSSQLLocalDB;Database=AutoServiceDB;Trusted_Connection=True;TrustServerCertificate=True;`

You can override `ConnectionStrings:DefaultConnection` in local user secrets to use another DB without committing machine-specific changes. The API **automatically applies EF migrations at startup**, including the new `Appointments` table. Do not manually recreate a pre-existing database with `EnsureCreated`, and do not delete a database just to fix migration conflicts.

## JWT secret

For a fresh clone, run these **PowerShell-compatible** commands from the solution root (Visual Studio Package Manager Console supports them):

```powershell
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = New-Object byte[] 48
$rng.GetBytes($bytes)
$jwt = [Convert]::ToBase64String($bytes)
dotnet user-secrets set "Jwt:Key" "$jwt" --project AutoService/AutoService.csproj
```

Never commit `Jwt:Key` or real passwords.

## Local development accounts

When running the API in **Development** for the first time, it creates three mechanic accounts in SQL Server if their email addresses do not already exist. It also creates a demo admin **only when the database has no Admin role account**.

| Role | Email |
| --- | --- |
| Admin (if none exists) | `admin@orlrepair.test` |
| Mechanic 1 | `mechanik1@orlrepair.test` |
| Mechanic 2 | `mechanik2@orlrepair.test` |
| Mechanic 3 | `mechanik3@orlrepair.test` |

For each newly created account, the **random password is printed once** in the API startup console with the line `ORLrepair DEVELOPMENT new account:`. Copy passwords when they first appear; the app does not print stored passwords later. Existing users and password hashes are never overwritten.

To choose specific local passwords before first startup, set user secrets (12+ characters each):

```powershell
dotnet user-secrets set "DevelopmentAccounts:AdminPassword" "YOUR_LONG_TEST_PASSWORD" --project AutoService/AutoService.csproj
dotnet user-secrets set "DevelopmentAccounts:Mechanic1Password" "YOUR_LONG_TEST_PASSWORD" --project AutoService/AutoService.csproj
dotnet user-secrets set "DevelopmentAccounts:Mechanic2Password" "YOUR_LONG_TEST_PASSWORD" --project AutoService/AutoService.csproj
dotnet user-secrets set "DevelopmentAccounts:Mechanic3Password" "YOUR_LONG_TEST_PASSWORD" --project AutoService/AutoService.csproj
```

Development seeding is **disabled in production**. If an Admin already exists (such as one created with `BootstrapAdmin:Email` and `BootstrapAdmin:Password`), its credentials remain unchanged.

## Booking flow

1. Anyone can see the public marketing pages and open **Broneeri aeg**.
2. To submit a booking, a visitor registers a customer account or logs in.
3. The customer enters their car, service, date/time and notes. An owned car is reused by license plate or created automatically.
4. The appointment is stored with status `Pending`.
5. **Admin → Broneeringud** can confirm, cancel, or assign one of the mechanic accounts.
6. **Mechanic → Minu ajad** lists assigned appointments; mechanics can mark assigned appointments completed.
7. **Customer → Minu broneeringud** shows the submitted bookings and their statuses; customer can cancel a pending request.

Time selection is a **request**, not a guaranteed slot. Real-time capacity checking is not implemented. Existing repair orders, invoices and work logs remain separate from booking records.

## Modules

| Project | Responsibility |
| --- | --- |
| `AutoService.MVC` | ORLrepair website, registration, booking, dashboards |
| `AutoService` | Authenticated Web API, JWT, Swagger and SignalR |
| `AutoService.Core` | Entities, business rules and services |
| `AutoService.Infrastructure` | EF Core, migrations and SQL Server repositories |
| `AutoService.Worker` | HTTP-based maintenance and order notifications |
| `AutoService.Tests` | xUnit/Moq tests |

Run `dotnet build AutoServiceManagement.slnx` and `dotnet test AutoServiceManagement.slnx` to validate the solution. A green build does **not** substitute for checking LocalDB migrations and the full booking process in a browser.

## Worker setup

Using an admin JWT, call `POST /api/auth/staff` to create a service user (role `Service`). Configure Worker user secrets:

```powershell
dotnet user-secrets set "Worker:Email" "worker@example.test" --project AutoService.Worker/AutoService.Worker.csproj
dotnet user-secrets set "Worker:Password" "YOUR_LONG_WORKER_PASSWORD" --project AutoService.Worker/AutoService.Worker.csproj
dotnet user-secrets set "Api:BaseUrl" "https://localhost:7146" --project AutoService.Worker/AutoService.Worker.csproj
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project AutoService.Worker/AutoService.Worker.csproj
```

Notifications are stored in the database, not emailed or sent by SMS. Protect production JWT and staff accounts.
