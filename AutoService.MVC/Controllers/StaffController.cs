using System.Net.Http.Headers;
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
        public async Task<IActionResult> SetGrossRate(int id, decimal hourlyGrossRate)
        {
            if (!IsAdmin) return RedirectToAction("Login", "Account");

            if (hourlyGrossRate < 0.01m || hourlyGrossRate > 1000m)
            {
                TempData["Error"] = "Brutotunnitasu peab olema vahemikus 0,01–1000 €.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var response = await Api().PutAsJsonAsync(
                    $"api/staff/{id}/gross-rate", new { HourlyGrossRate = hourlyGrossRate });
                TempData[response.IsSuccessStatusCode ? "Success" : "Error"] =
                    response.IsSuccessStatusCode
                        ? "Mehaaniku brutotunnitasu on uuendatud."
                        : "Tunnitasu ei saanud salvestada.";
            }
            catch (HttpRequestException)
            {
                TempData["Error"] = "API ei ole saadaval.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
