using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Recipts_Verification.Models;

namespace Recipts_Verification.Controllers;

public class HomeController : Controller
{
    [AllowAnonymous]
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var module = User.FindFirst(AppModules.ClaimType)?.Value;
            var home = AppModules.Find(module) ?? AppModules.Find(AppModules.ReceiptVerification)!;
            return RedirectToAction("Index", "Home", new { area = home.AreaName });
        }

        return RedirectToAction("Login", "Account");
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
