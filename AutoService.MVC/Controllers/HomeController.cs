using AutoService.MVC.Models;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace AutoService.MVC.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index() => View();
        public IActionResult Services() => View();
        public IActionResult Works() => View();
        public IActionResult About() => View();
        public IActionResult Team() => View();

        public IActionResult Privacy() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
