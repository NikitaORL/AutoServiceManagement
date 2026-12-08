using System.Net;
using System.Net.Http.Headers;
using System.Globalization;
using System.Net.Http.Json;
using AutoService.MVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace AutoService.MVC.Controllers
{
    public class StaffController : Controller
    {
        private readonly IHttpClientFactory _factory;

        public StaffController(IHttpClientFactory factory) => _factory = factory;

        private bool IsAdmin =>
            HttpContext.Session.GetString("Role") == "Admin" &&
            !string.IsNullOrEmpty(HttpContext.Session.GetString("Token"));

        private HttpClient Api()
        {
            var client = _factory.CreateClient("AutoServiceApi");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", HttpContext.Session.GetString("Token"));
            return client;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!IsAdmin) return RedirectToAction("Login", "Account");

            try
            {
                var response = await Api().GetAsync("api/staff");
                if (!response.IsSuccessStatusCode)
                    return StatusCode(502, "Mehaanikute andmeid ei saanud laadida.");

                var staff = await response.Content.ReadFromJsonAsync<List<StaffMemberViewModel>>();
                return View(staff ?? new List<StaffMemberViewModel>());
            }
            catch (HttpRequestException)
            {
                return StatusCode(503, "API ei ole saadaval.");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetGrossRate(int id, string? hourlyGrossRate)
        {
            if (!IsAdmin) return RedirectToAction("Login", "Account");

            // HTML number inputs send their value with a dot even when the OS/browser
            // uses a comma decimal separator (e.g. Estonian locale).
            // Bind as string to avoid a culture-dependent ASP.NET MVC decimal conversion.
            string raw = hourlyGrossRate?.Trim().Replace(',', '.') ?? "";
            if (!decimal.TryParse(raw,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var rate))
            {
                TempData["Error"] = "Sisesta korrektne brutotunnitasu (näiteks 12,50 või 12.50).";
                return RedirectToAction(nameof(Index));
            }

            if (id <= 0 || rate < 0.01m || rate > 1000m ||
                decimal.Round(rate, 2) != rate)
            {
                TempData["Error"] = "Brutotunnitasu peab olema 0,01–1000 € ja kuni kahe komakohaga.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                using var response = await Api().PutAsJsonAsync(
                    $"api/staff/{id}/gross-rate", new { HourlyGrossRate = rate });

                if (response.IsSuccessStatusCode)
                {
                    TempData["Success"] = "Mehaaniku brutotunnitasu on uuendatud.";
                }
                else
                {
                    string message = response.StatusCode switch
                    {
                        HttpStatusCode.BadRequest => "Tunnitasu ei sobi. Kontrolli sisestatud summat.",
                        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                            "Sisselogimine on aegunud või puudub administraatori õigus. Logi uuesti sisse.",
                        HttpStatusCode.NotFound =>
                            "Mehaanikut ei leitud. Veendu, et käivitatud on uusim AutoService API.",
                        HttpStatusCode.InternalServerError =>
                            "Serveri viga (500). Kontrolli AutoService konsooli ja andmebaasi migratsioone.",
                        _ => $"Tunnitasu salvestamine ebaõnnestus (HTTP {(int)response.StatusCode})."
                    };

                    if (response.StatusCode == HttpStatusCode.BadRequest)
                    {
                        try
                        {
                            var error = await response.Content.ReadFromJsonAsync<StaffApiError>();
                            if (!string.IsNullOrWhiteSpace(error?.Message))
                                message = error.Message;
                        }
                        catch (System.Text.Json.JsonException) { }
                        catch (NotSupportedException) { }
                    }

                    TempData["Error"] = message;
                }
            }
            catch (HttpRequestException)
            {
                TempData["Error"] = "API ei ole saadaval. Käivita AutoService ja proovi uuesti.";
            }

            return RedirectToAction(nameof(Index));
        }

        private sealed class StaffApiError
        {
            public string? Message { get; set; }
        }
    }
}
