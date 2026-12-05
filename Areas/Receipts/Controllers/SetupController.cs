using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Recipts_Verification.Data;
using Recipts_Verification.Filters;
using Recipts_Verification.Models;

namespace Recipts_Verification.Areas.Receipts.Controllers;

[Area("Receipts")]
[Authorize]
[RequireModule(AppModules.ReceiptVerification)]
public class SetupController : Controller
{
    private readonly ConfigurationsRepository _configurationsRepository;

    public SetupController(ConfigurationsRepository configurationsRepository)
    {
        _configurationsRepository = configurationsRepository;
    }

    [HttpGet]
    public IActionResult Index() => RedirectToAction(nameof(Configs));

    [HttpGet]
    public async Task<IActionResult> Configs(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Configs";
        var items = await _configurationsRepository.GetAllAsync(cancellationToken);
        return View(items);
    }

    [HttpGet]
    public IActionResult CreateConfig()
    {
        ViewData["Title"] = "Add Config";
        return View(new ConfigFormModel { IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateConfig(ConfigFormModel model, CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Add Config";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await _configurationsRepository.ConfigKeyExistsAsync(model.ConfigKey, null, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.ConfigKey), "Config key already exists.");
            return View(model);
        }

        await _configurationsRepository.CreateAsync(model, cancellationToken);
        TempData["Success"] = $"Config '{model.ConfigKey}' created successfully.";
        return RedirectToAction(nameof(Configs));
    }

    [HttpGet]
    public async Task<IActionResult> EditConfig(int id, CancellationToken cancellationToken)
    {
        var item = await _configurationsRepository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        ViewData["Title"] = $"Edit Config #{item.Id}";
        return View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditConfig(int id, ConfigFormModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        ViewData["Title"] = $"Edit Config #{model.Id}";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await _configurationsRepository.ConfigKeyExistsAsync(model.ConfigKey, model.Id, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.ConfigKey), "Config key already exists.");
            return View(model);
        }

        var ok = await _configurationsRepository.UpdateAsync(model, cancellationToken);
        if (!ok)
        {
            return NotFound();
        }

        TempData["Success"] = $"Config '{model.ConfigKey}' updated successfully.";
        return RedirectToAction(nameof(Configs));
    }

    [HttpGet]
    public async Task<IActionResult> DeleteConfig(int id, CancellationToken cancellationToken)
    {
        var item = await _configurationsRepository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        ViewData["Title"] = $"Delete Config #{item.Id}";
        return View(item);
    }

    [HttpPost, ActionName("DeleteConfig")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfigConfirmed(int id, CancellationToken cancellationToken)
    {
        var item = await _configurationsRepository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        var ok = await _configurationsRepository.DeleteAsync(id, cancellationToken);
        if (!ok)
        {
            TempData["Error"] = "Unable to delete config.";
            return RedirectToAction(nameof(DeleteConfig), new { id });
        }

        TempData["Success"] = $"Config '{item.ConfigKey}' deleted successfully.";
        return RedirectToAction(nameof(Configs));
    }
}
