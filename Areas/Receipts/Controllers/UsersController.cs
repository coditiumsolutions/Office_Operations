using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Recipts_Verification.Data;
using Recipts_Verification.Filters;
using Recipts_Verification.Models;

namespace Recipts_Verification.Areas.Receipts.Controllers;

[Area("Receipts")]
[Authorize]
[RequireModule(AppModules.ReceiptVerification)]
public class UsersController : Controller
{
    private static readonly string[] AllowedRoles = ["Admin", "Audit"];
    private readonly UsersRepository _usersRepository;

    public UsersController(UsersRepository usersRepository)
    {
        _usersRepository = usersRepository;
    }

    [HttpGet]
    public IActionResult Index() => RedirectToAction(nameof(EditUsers));

    [HttpGet]
    public IActionResult AddUsers()
    {
        return View(new UserFormModel
        {
            Role = "Audit",
            IsActive = true,
            MustChangePassword = true
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddUsers(UserFormModel model, CancellationToken cancellationToken)
    {
        NormalizeRole(model);

        if (string.IsNullOrWhiteSpace(model.Password))
        {
            ModelState.AddModelError(nameof(model.Password), "Password is required.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await _usersRepository.UserNameExistsAsync(model.UserName, null, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.UserName), "User name already exists.");
            return View(model);
        }

        var createdBy = GetCurrentUserId();
        var id = await _usersRepository.CreateAsync(model, model.Password!, createdBy, cancellationToken);
        TempData["Success"] = $"User '{model.UserName}' created successfully.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> EditUsers(CancellationToken cancellationToken)
    {
        var users = await _usersRepository.GetAllAsync(cancellationToken);
        return View(users);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var user = await _usersRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        return View(user);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UserFormModel model, CancellationToken cancellationToken)
    {
        if (id != model.UserId)
        {
            return BadRequest();
        }

        NormalizeRole(model);

        // Password optional on edit.
        if (string.IsNullOrWhiteSpace(model.Password))
        {
            ModelState.Remove(nameof(model.Password));
            ModelState.Remove(nameof(model.ConfirmPassword));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await _usersRepository.UserNameExistsAsync(model.UserName, model.UserId, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.UserName), "User name already exists.");
            return View(model);
        }

        var updatedBy = GetCurrentUserId();
        var ok = await _usersRepository.UpdateAsync(model, model.Password, updatedBy, cancellationToken);
        if (!ok)
        {
            return NotFound();
        }

        TempData["Success"] = $"User '{model.UserName}' updated successfully.";
        return RedirectToAction(nameof(EditUsers));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var user = await _usersRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        return View(user);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, string mode, CancellationToken cancellationToken)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == id)
        {
            TempData["Error"] = "You cannot delete or deactivate your own account while logged in.";
            return RedirectToAction(nameof(EditUsers));
        }

        if (string.Equals(mode, "deactivate", StringComparison.OrdinalIgnoreCase))
        {
            await _usersRepository.DeactivateAsync(id, currentUserId, cancellationToken);
            TempData["Success"] = "User deactivated successfully.";
            return RedirectToAction(nameof(EditUsers));
        }

        var (success, error) = await _usersRepository.DeleteAsync(id, cancellationToken);
        if (!success)
        {
            TempData["Error"] = error ?? "Unable to delete user.";
            // Fall back to deactivate suggestion already in message.
            return RedirectToAction(nameof(Delete), new { id });
        }

        TempData["Success"] = "User deleted successfully.";
        return RedirectToAction(nameof(EditUsers));
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) ? id : null;
    }

    private void NormalizeRole(UserFormModel model)
    {
        if (!AllowedRoles.Contains(model.Role, StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.Role), "Role must be Admin or Audit.");
            model.Role = "Audit";
        }
        else
        {
            model.Role = AllowedRoles.First(r => r.Equals(model.Role, StringComparison.OrdinalIgnoreCase));
        }
    }
}
