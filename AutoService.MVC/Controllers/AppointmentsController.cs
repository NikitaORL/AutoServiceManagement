using System.Net.Http.Headers;
using System.Net;
using System.Net.Http.Json;
using AutoService.MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace AutoService.MVC.Controllers
{
    public class AppointmentsController : Controller
    {
        private readonly IHttpClientFactory _factory;

        public AppointmentsController(IHttpClientFactory factory)
        {
            _factory = factory;
        }

        private string Role => HttpContext.Session.GetString("Role") ?? "";
        private bool LoggedIn => !string.IsNullOrEmpty(HttpContext.Session.GetString("Token"));

        private HttpClient Api()
        {
            var client = _factory.CreateClient("AutoServiceApi");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", HttpContext.Session.GetString("Token"));
            return client;
        }

        [HttpGet]
        public IActionResult Create([FromQuery] string? service)
        {
            ViewBag.LoggedIn = LoggedIn && Role == "Customer";
            var booking = new AppointmentFormViewModel();
            if (new[] { "Hooldus", "Diagnostika", "Pidurid", "Rehvid", "Mootor" }
                .Contains(service))
                booking.Service = service!;
            return View(booking);
        }

        [HttpGet]
        public async Task<IActionResult> AvailableSlots([FromQuery] DateTime date, [FromQuery] string service)
        {
            if (date == default || string.IsNullOrWhiteSpace(service))
                return BadRequest(new { message = "Vali teenus ja kuupäev." });

            try
            {
                var client = _factory.CreateClient("AutoServiceApi");
                var response = await client.GetAsync(
                    $"api/appointments/availability?date={date:yyyy-MM-dd}&service={Uri.EscapeDataString(service)}");
                if (!response.IsSuccessStatusCode)
                    return StatusCode((int)response.StatusCode, new { message = "Aegu ei saanud laadida." });

                var result = await response.Content.ReadFromJsonAsync<AvailableSlotsViewModel>();
                return Json(result ?? new AvailableSlotsViewModel());
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, new { message = "Broneerimiskalender pole saadaval." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AppointmentFormViewModel booking)
        {
            if (!LoggedIn)
                return RedirectToAction("Login", "Account", new { returnUrl = "/Appointments/Create" });

            if (Role != "Customer")
                return RedirectToAction("Index", "Home");

            ViewBag.LoggedIn = true;
            if (!ModelState.IsValid)
                return View(booking);

            try
            {
                var response = await Api().PostAsJsonAsync("api/appointments", booking);
                if (response.IsSuccessStatusCode)
                {
                    TempData["Success"] = "Broneerimistaotlus saadetud! Võtame sinuga ühendust.";
                    return RedirectToAction("Mine");
                }

                var error = await response.Content.ReadFromJsonAsync<ApiMessage>();
                ModelState.AddModelError("", response.StatusCode == HttpStatusCode.Conflict
                    ? error?.Message ?? "See aeg on juba hõivatud. Vali teine aeg."
                    : error?.Message ?? "Broneerimine ebaõnnestus. Kontrolli valitud aega ja auto andmeid.");
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError("", "Serveriga ei saanud ühendust.");
            }

            return View(booking);
        }

        private async Task<IActionResult> List(string endpoint, string role)
        {
            if (!LoggedIn) return RedirectToAction("Login", "Account");
            if (Role != role) return RedirectToAction("Index", "Home");

            try
            {
                var model = new AppointmentListViewModel
                {
                    Role = role,
                    CanClearTestBookings = role == "Admin" &&
                        HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment(),
                    Items = await Api().GetFromJsonAsync<List<AppointmentViewModel>>(endpoint) ?? new()
                };

                if (role == "Admin")
                    model.Mechanics = await Api().GetFromJsonAsync<List<MechanicOption>>(
                        "api/appointments/mechanics") ?? new();

                return View("List", model);
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, "API ei ole saadaval.");
            }
        }

        public Task<IActionResult> Mine() => List("api/appointments/mine", "Customer");
        public Task<IActionResult> Manage() => List("api/appointments", "Admin");
        public Task<IActionResult> Assigned() => List("api/appointments/assigned", "Mechanic");

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBooking(int id, int? mechanicUserId, string status)
        {
            if (!LoggedIn || Role != "Admin") return RedirectToAction("Index", "Home");

            if (status != "Pending" && status != "Confirmed" &&
                status != "Completed" && status != "Cancelled")
                return BadRequest();

            try
            {
                var response = await Api().PutAsJsonAsync($"api/appointments/{id}/manage",
                    new { MechanicUserId = mechanicUserId, Status = status });

                var error = response.IsSuccessStatusCode ? null
                    : await response.Content.ReadFromJsonAsync<ApiMessage>();
                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode
                    ? "Broneering salvestatud."
                    : error?.Message ?? "Broneeringut ei saanud salvestada.";
            }
            catch (HttpRequestException)
            {
                TempData["Error"] = "API ei ole saadaval.";
            }

            return RedirectToAction("Manage");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(int id, int mechanicUserId)
        {
            if (!LoggedIn || Role != "Admin") return RedirectToAction("Index", "Home");

            try
            {
                var response = await Api().PutAsJsonAsync($"api/appointments/{id}/assign",
                    new { MechanicUserId = mechanicUserId });
                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode ? "Mehaanik määratud." : "Mehaaniku määramine ebaõnnestus.";
            }
            catch (HttpRequestException) { TempData["Error"] = "API ei ole saadaval."; }

            return RedirectToAction("Manage");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetDuration(int id, string endTime)
        {
            if (!LoggedIn || (Role != "Mechanic" && Role != "Admin"))
                return RedirectToAction("Login", "Account");

            if (string.IsNullOrWhiteSpace(endTime))
            {
                TempData["Error"] = "Vali töö lõppkellaaeg.";
                return RedirectToAction(Role == "Admin" ? "Manage" : "Assigned");
            }

            try
            {
                var response = await Api().PutAsJsonAsync($"api/appointments/{id}/duration",
                    new { EndTime = endTime });
                var error = response.IsSuccessStatusCode ? null
                    : await response.Content.ReadFromJsonAsync<ApiMessage>();
                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode
                    ? "Töö lõppkellaaeg salvestatud. Kalendris on ajavahemik nüüd hõivatud."
                    : error?.Message ?? "Ajavahemikku ei saanud salvestada.";
            }
            catch (HttpRequestException)
            {
                TempData["Error"] = "API ei ole saadaval.";
            }

            return RedirectToAction(Role == "Admin" ? "Manage" : "Assigned");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearTestBookings()
        {
            if (!LoggedIn || Role != "Admin" ||
                !HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment())
                return NotFound();

            try
            {
                var response = await Api().PostAsJsonAsync("api/appointments/clear-test-bookings",
                    new { Confirmation = "DELETE ALL TEST APPOINTMENTS" });
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<ClearTestBookingsResult>();
                    TempData["Success"] =
                        $"Testbroneeringud kustutatud: {result?.Removed ?? 0}. Autod ja kliendid säilitati.";
                }
                else
                {
                    TempData["Error"] = "Testbroneeringuid ei saanud kustutada.";
                }
            }
            catch (HttpRequestException)
            {
                TempData["Error"] = "API ei ole saadaval.";
            }

            return RedirectToAction("Manage");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeStatus(int id, string status)
        {
            if (!LoggedIn || (Role != "Admin" && Role != "Mechanic"))
                return RedirectToAction("Index", "Home");

            if (!new[] { "Pending", "Confirmed", "Completed", "Cancelled" }.Contains(status))
                return BadRequest();

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Patch, $"api/appointments/{id}/status")
                {
                    Content = JsonContent.Create(new { Status = status })
                };
                var response = await Api().SendAsync(request);
                var error = response.IsSuccessStatusCode ? null
                    : await response.Content.ReadFromJsonAsync<ApiMessage>();
                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode ? "Staatus muudetud."
                    : error?.Message ?? "Staatust ei saanud muuta.";
            }
            catch (HttpRequestException) { TempData["Error"] = "API ei ole saadaval."; }

            return RedirectToAction(Role == "Admin" ? "Manage" : "Assigned");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            if (!LoggedIn || Role != "Customer")
                return RedirectToAction("Login", "Account");

            try
            {
                var response = await Api().PostAsync($"api/appointments/{id}/cancel", null);
                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode ? "Broneering tühistatud." : "Broneeringut ei saa enam tühistada.";
            }
            catch (HttpRequestException) { TempData["Error"] = "API ei ole saadaval."; }

            return RedirectToAction("Mine");
        }
    }

    public class ClearTestBookingsResult
    {
        public int Removed { get; set; }
    }

    public class ApiMessage
    {
        public string Message { get; set; } = "";
    }
}
