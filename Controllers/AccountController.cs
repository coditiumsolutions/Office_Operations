using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Recipts_Verification.Data;
using Recipts_Verification.Models;

namespace Recipts_Verification.Controllers;

public class AccountController : Controller
{
    private readonly UsersRepository _usersRepository;

    public AccountController(UsersRepository usersRepository)
    {
        _usersRepository = usersRepository;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToModuleHome(User.FindFirst(AppModules.ClaimType)?.Value, returnUrl);
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View("ModuleSelect");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult LoginReceipt(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToModuleHome(AppModules.ReceiptVerification, returnUrl);
        }

        return View(new LoginViewModel
        {
            ReturnUrl = returnUrl,
            Module = AppModules.ReceiptVerification
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult LoginPropertyTax(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToModuleHome(AppModules.PropertyTax, returnUrl);
        }

        return View(new LoginViewModel
        {
            ReturnUrl = returnUrl,
            Module = AppModules.PropertyTax
        });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!AppModules.IsValid(model.Module))
        {
            ModelState.AddModelError(nameof(model.Module), "Please select a valid module.");
        }

        if (!ModelState.IsValid)
        {
            return LoginViewForModule(model);
        }

        var module = AppModules.Normalize(model.Module);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (user, failure) = await _usersRepository.AuthenticateAsync(
            model.UserName,
            model.Password,
            ip,
            module,
            cancellationToken);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, failure ?? "Invalid user name or password.");
            return LoginViewForModule(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.GivenName, user.DisplayName ?? user.UserName),
            new(ClaimTypes.Role, user.Role),
            new(AppModules.ClaimType, module)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        var authProperties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe,
            ExpiresUtc = model.RememberMe ? DateTimeOffset.UtcNow.AddDays(7) : DateTimeOffset.UtcNow.AddHours(8)
        };

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProperties);
        return RedirectToModuleHome(module, model.ReturnUrl);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var module = User.FindFirst(AppModules.ClaimType)?.Value;
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        var def = AppModules.Find(module);
        if (def is not null)
        {
            return RedirectToAction(def.LoginAction);
        }

        return RedirectToAction(nameof(Login));
    }

    private IActionResult LoginViewForModule(LoginViewModel model)
    {
        var viewName = string.Equals(model.Module, AppModules.PropertyTax, StringComparison.OrdinalIgnoreCase)
            ? "LoginPropertyTax"
            : "LoginReceipt";
        return View(viewName, model);
    }

    private IActionResult RedirectToModuleHome(string? module, string? returnUrl)
    {
        var def = AppModules.Find(module) ?? AppModules.Find(AppModules.ReceiptVerification)!;
        var homePath = "/" + def.RoutePrefix;

        if (!string.IsNullOrWhiteSpace(returnUrl)
            && Url.IsLocalUrl(returnUrl)
            && returnUrl.StartsWith(homePath, StringComparison.OrdinalIgnoreCase))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home", new { area = def.AreaName });
    }
}
