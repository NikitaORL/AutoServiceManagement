using System.Net.Http.Headers;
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
        public IActionResult Create()
        {
            ViewBag.LoggedIn = LoggedIn && Role == "Customer";
            return View(new AppointmentFormViewModel());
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

                ModelState.AddModelError("", "Broneerimine ebaõnnestus. Kontrolli kuupäeva ja sõiduki andmeid.");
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

                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode
                    ? "Broneering salvestatud. Määratud mehaanik ja staatus on uuendatud."
                    : response.StatusCode == System.Net.HttpStatusCode.BadRequest
                        ? "Kinnitatud broneeringule tuleb valida mehaanik."
                        : "Broneeringut ei saanud salvestada.";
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
                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode ? "Staatus muudetud." : "Staatust ei saanud muuta.";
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
}
