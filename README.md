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


## Appointment calendar (December 2026 update)

The workshop calendar is **one shared service bay** (no overlapping cars, even when assigned to different mechanics). A new request reserves a one-hour interval. Requests marked `Pending` and `Confirmed` occupy their slots; `Cancelled` and `Completed` release them. The workday is **Monday to Friday, 09:00–18:00, Europe/Tallinn**.

On **Broneeri aeg**, choose a date first. The website fetches genuinely free 60-minute start times in 30-minute steps using the public `GET /api/appointments/availability?date=YYYY-MM-DD` endpoint. The server independently checks availability on `POST /api/appointments`: a conflicting request receives HTTP 409 with a user-readable message. A SQL Server application lock plus a transaction prevents two simultaneous submissions from taking the same slot.

**Mechanic → Minu tööd**: choose a duration in 30-minute increments (30–480 minutes) and press **Kinnita aeg**. The assigned mechanic can change the duration, subject to workshop hours and the other existing reservations. A collision returns HTTP 409 without modifying the booking. Legacy bookings with non-round start minutes are still editable. Existing records migrate with a default duration of 60 minutes.

The new migration `20261207180000_AddAppointmentDurations` adds `Appointments.DurationMinutes` and an index for finding busy slots. `AutoService` applies migrations at startup.

Cars with related appointments or repair orders are **not deleted**: the API returns HTTP 409 instead of an unhandled SQL foreign-key exception, keeping history intact.

The **Meeskond** page publicly introduces Martin, Ilja and Nikita and shows supplied staff portraits under `AutoService.MVC/wwwroot/images/`.

### Manual smoke test in Visual Studio

1. Stop both running projects and pull `main`. Rebuild and start `AutoService` (HTTPS, Development) and `AutoService.MVC`.
2. Log in as a Customer. Choose an available slot on a weekday and submit a booking.
3. Attempt a second booking at the same time. It must not be offered; an API replay must return HTTP 409.
4. Sign in as Admin, assign one named mechanic, save the booking.
5. Sign in as that mechanic, open **Minu tööd**, set 120 minutes and confirm. The slot list for customers should now exclude the full 120-minute period. If an adjacent booking blocks the extension, the mechanic should see a conflict message instead.
6. In Admin → Autod, try deleting a car with a booking. It should show an explanation instead of crashing.
7. Open **Meeskond** without logging in and verify all three portraits are visible.

GitHub Actions compiles the solution and runs the unit tests; **SQL Server LocalDB and browser interactions must still be verified on your machine**.

## Exact appointment times and development cleanup (December 2026)

Customers pick a **start time** on a half-hour grid during workshop hours (weekdays, 09:00–18:00). A new request reserves only its precise start time until the mechanic defines an end. The admin assigns a mechanic. The assigned mechanic then enters an **exact end time** in five-minute increments, e.g. **13:00–15:20**. The API validates the interval and checks it against all pending/confirmed bookings in the single shared workshop calendar. Expansions that collide with another booking are rejected; the other booking must be moved or cancelled first. Availability shows free starts in green, occupied starts in red, and displays actual occupied start/end ranges. The backend rechecks availability when booking and when updating end time; simultaneous updates are serialized using a database application lock.

For wiping demo appointments without deleting customers, vehicles, repair orders or staff, sign in as Admin while **both the API and the MVC application run in Development**, go to **Broneeringud** and click **Kustuta kõik testbroneeringud**. Confirm the warning. It deletes **every row from Appointments**, including any real records stored in the development database, and cannot be undone. This cleanup action is disabled in production and is never executed automatically at startup. Consider backing up your local database before clearing the bookings.

## Start-only bookings (December 7, 2026)

After this update, new appointments are created with `DurationMinutes = 0`: the customer picks only the start, and the mechanic supplies an exact end later. A booking with unknown end reserves its precise start only, not an assumed hour. Two customers cannot choose identical starts. Already scheduled [start, end) intervals also block any contained start. A mechanic cannot stretch their appointment over another customer's previously reserved start. The calendar marks reserved starts red; unscheduled bookings display only their start with no fabricated end. Older appointments keep their saved durations. The migration changes only the database default for new bookings.

## Automatic specialist routing and independent staff calendars (December 7, 2026)

- `Diagnostika` and `Hooldus` go directly to Ilja (`illia@orlrepair.com`).
- `Rehvid` and `Pidurid` go directly to Martin (`martin@orlrepair.com`).
- `Mootor` goes directly to Nikita (`nikita@orlrepair.com`).
- The unsupported `Muu` option has been removed from the new public booking form. Existing historical bookings are preserved.
- The booking API resolves the mechanic from the selected service at creation, writes `AssignedMechanicUserId`, and checks conflicts only against that mechanic's open appointments. A busy motor specialist does not block a tire-service appointment at the same time.
- The customer booking calendar refreshes whenever the **service** or **date** changes and shows the specialist. Existing mechanic-determined end times and start-only holds still apply, but only on the relevant calendar.
- The admin's **Mehaanikud** page shows each employee, expertise, active bookings and **hourly gross pay**. The rate is editable only by Admin via `PUT /api/staff/{id}/gross-rate`, stored in nullable `Users.HourlyGrossRate` (decimal(10,2)). Unset rates remain blank until explicitly entered; they are not customer-facing service prices.
- This schema migration adds only a nullable gross-rate column. Old bookings and previously assigned mechanics remain unchanged. Administrators can still manage legacy bookings and statuses. Known services cannot be reassigned to the wrong specialist.
