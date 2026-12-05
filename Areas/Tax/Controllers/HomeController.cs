using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Recipts_Verification.Filters;
using Recipts_Verification.Models;

namespace Recipts_Verification.Areas.Tax.Controllers;

[Area("Tax")]
[Authorize]
[RequireModule(AppModules.PropertyTax)]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        ViewData["Title"] = "Property Tax Dashboard";
        ViewData["NavSection"] = "Dashboard";
        return View();
    }
}
