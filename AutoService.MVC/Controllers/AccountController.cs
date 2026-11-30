using AutoService.MVC.Models;
using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Json;

namespace AutoService.MVC.Controllers
{
    public class AccountController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;

        public AccountController(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new LoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            if (!ModelState.IsValid) return View(model);

            var client = _httpClientFactory.CreateClient("AutoServiceApi");
            try
            {
                var response = await client.PostAsJsonAsync("api/auth/login", model);
                if (!response.IsSuccessStatusCode)
                {
                    ModelState.AddModelError("", "Vale e-post või parool.");
                    return View(model);
                }

                var result = await response.Content.ReadFromJsonAsync<LoginResult>();
                if (result == null || string.IsNullOrEmpty(result.Token))
                {
                    ModelState.AddModelError("", "Sisselogimine ebaõnnestus.");
                    return View(model);
                }

                HttpContext.Session.SetString("Token", result.Token);
                HttpContext.Session.SetString("Role", result.Role);

                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return LocalRedirect(returnUrl);

                return result.Role switch
                {
                    "Admin" => RedirectToAction("Admin", "Dashboard"),
                    "Mechanic" => RedirectToAction("Assigned", "Appointments"),
                    _ => RedirectToAction("Index", "MyAccount")
                };
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError("", "Serveriga ei saanud ühendust. Käivita AutoService API.");
                return View(model);
            }
        }

        [HttpGet]
        public IActionResult Register(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new RegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            if (!ModelState.IsValid) return View(model);

            try
            {
                var client = _httpClientFactory.CreateClient("AutoServiceApi");
                var response = await client.PostAsJsonAsync("api/auth/register", new
                {
                    model.FirstName,
                    model.LastName,
                    model.Email,
                    model.Password
                });

                if (!response.IsSuccessStatusCode)
                {
                    ModelState.AddModelError("", "Seda e-posti võidakse juba kasutada või andmed pole sobivad.");
                    return View(model);
                }

                // Reuse the normal login flow after registration.
                var login = await client.PostAsJsonAsync("api/auth/login", new
                {
                    model.Email,
                    model.Password
                });
                if (!login.IsSuccessStatusCode)
                    return RedirectToAction("Login", new { returnUrl });

                var result = await login.Content.ReadFromJsonAsync<LoginResult>();
                if (result == null) return RedirectToAction("Login", new { returnUrl });

                HttpContext.Session.SetString("Token", result.Token);
                HttpContext.Session.SetString("Role", result.Role);

                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return LocalRedirect(returnUrl);

                return RedirectToAction("Index", "MyAccount");
            }
            catch (HttpRequestException)
            {
                ModelState.AddModelError("", "Serveriga ei saanud ühendust. Proovi hiljem uuesti.");
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }
    }

    public class LoginResult
    {
        public string Token { get; set; } = "";
        public string Role { get; set; } = "";
    }
}
