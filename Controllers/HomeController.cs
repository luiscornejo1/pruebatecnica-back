using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using AuthenticationApp.Models;

namespace AuthenticationApp.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        // Redirigir a login si no hay sesión activa
        if (HttpContext.Session.GetString("UserId") == null)
        {
            return RedirectToAction("Login", "Auth");
        }
        return RedirectToAction("Dashboard", "Auth");
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
