using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Recipts_Verification.Filters;
using Recipts_Verification.Models;

namespace Recipts_Verification.Areas.Receipts.Controllers;

[Area("Receipts")]
[Authorize]
[RequireModule(AppModules.ReceiptVerification)]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        ViewData["Title"] = "Dashboard";
        ViewData["NavSection"] = "Dashboard";
        return View();
    }

    [HttpGet]
    public IActionResult Privacy()
    {
        return View();
    }
}
