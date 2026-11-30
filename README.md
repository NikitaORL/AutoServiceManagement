# ORLrepair — AutoService Management System

Estonian-language auto workshop application built with ASP.NET Core MVC, Web API, Entity Framework Core, SQL Server LocalDB and a Worker service.

## Run locally

Set both `AutoService` (API, https://localhost:7146) and `AutoService.MVC` (website, https://localhost:7021) as startup projects in Visual Studio. The public website pages do not require login.

The API automatically applies EF Core migrations when started. Do not delete the database when changing demo accounts.

## Named development accounts

When API environment is `Development`, it creates or updates the local demo accounts:

| Role | Name | Login email |
| --- | --- | --- |
| Admin | Администратор | `admin@orlrepair.com` |
| Mechanic | Илья | `illia@orlrepair.com` |
| Mechanic | Мартин | `martin@orlrepair.com` |
| Mechanic | Никита | `nikita@orlrepair.com` |

On first startup with this version, the previous demo emails ending `@orlrepair.test` are renamed in place. Their **database IDs remain the same**, preserving existing booking assignments. The `@orlrepair.com` addresses are demo login names, **not configured mailboxes**.

Set your local test passwords via **Visual Studio Package Manager Console**, using passwords of at least 12 characters. These secrets also reset passwords on existing matching demo accounts:

```powershell
dotnet user-secrets set "DevelopmentAccounts:AdminPassword" "YOUR_LOCAL_ADMIN_PASSWORD" --project AutoService/AutoService.csproj
dotnet user-secrets set "DevelopmentAccounts:Mechanic1Password" "YOUR_LOCAL_ILLIA_PASSWORD" --project AutoService/AutoService.csproj
dotnet user-secrets set "DevelopmentAccounts:Mechanic2Password" "YOUR_LOCAL_MARTIN_PASSWORD" --project AutoService/AutoService.csproj
dotnet user-secrets set "DevelopmentAccounts:Mechanic3Password" "YOUR_LOCAL_NIKITA_PASSWORD" --project AutoService/AutoService.csproj
```

**Never store passwords or JWT secrets in README or other Git-tracked files.** Existing staff IDs and role assignments are retained; existing non-demo admins are not changed. The seed behavior is disabled outside Development.

To configure JWT on a new clone:

```powershell
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = New-Object byte[] 48
$rng.GetBytes($bytes)
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes)) --project AutoService/AutoService.csproj
```

## Booking workflow

1. A customer registers or logs in and submits a request under **Broneeri aeg**.
2. **Admin → Broneeringud:** choose mechanic and status together, then click **Salvesta broneering ja mehaanik**. The assigned mechanic is immediately displayed by name.
3. **Mechanic → Minu tööd:** after login the mechanic sees their assigned bookings, and can mark them completed. Jobs are filtered by the signed-in mechanic's stable user ID.
4. Customers track booking status under **Minu broneeringud**.

**Appointments and RepairOrders are separate modules.** A booking does not automatically create a RepairOrder. Mechanic assignments for bookings appear under **Minu tööd**, not necessarily under the separate **Remonditööd** menu.

Build and test: `dotnet build AutoServiceManagement.slnx` and `dotnet test AutoServiceManagement.slnx`.
