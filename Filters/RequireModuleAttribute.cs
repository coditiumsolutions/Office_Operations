using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Recipts_Verification.Models;

namespace Recipts_Verification.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequireModuleAttribute : Attribute, IAuthorizationFilter
{
    private readonly string _module;

    public RequireModuleAttribute(string module)
    {
        _module = AppModules.Normalize(module);
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var current = user.FindFirst(AppModules.ClaimType)?.Value;
        if (AppModules.IsValid(current) && AppModules.Normalize(current!) == _module)
        {
            return;
        }

        var home = AppModules.Find(current) ?? AppModules.Find(AppModules.ReceiptVerification)!;
        context.Result = new RedirectToActionResult("Index", "Home", new { area = home.AreaName });
    }
}
