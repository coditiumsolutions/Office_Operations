using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Recipts_Verification.Data;
using Recipts_Verification.Filters;
using Recipts_Verification.Models;
using Recipts_Verification.Services;

namespace Recipts_Verification.Areas.Receipts.Controllers;

[Area("Receipts")]

[Authorize]
[RequireModule(AppModules.ReceiptVerification)]
public class ReceiptsController : Controller
{
    private static readonly HashSet<string> AllowedAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".gif", ".webp", ".doc", ".docx", ".xls", ".xlsx", ".txt"
    };

    private readonly BankDetailsRepository _repository;
    private readonly AttachmentsRepository _attachmentsRepository;
    private readonly AuditLogRepository _auditLogRepository;
    private readonly ConfigurationsRepository _configurationsRepository;
    private readonly ExcelImportService _excelImportService;
    private readonly IWebHostEnvironment _environment;

    public ReceiptsController(
        BankDetailsRepository repository,
        AttachmentsRepository attachmentsRepository,
        AuditLogRepository auditLogRepository,
        ConfigurationsRepository configurationsRepository,
        ExcelImportService excelImportService,
        IWebHostEnvironment environment)
    {
        _repository = repository;
        _attachmentsRepository = attachmentsRepository;
        _auditLogRepository = auditLogRepository;
        _configurationsRepository = configurationsRepository;
        _excelImportService = excelImportService;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        int? projectId,
        int? bankId,
        string? status,
        DateTime? dateFrom,
        DateTime? dateTo,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        if (dateFrom.HasValue && dateTo.HasValue && dateFrom.Value.Date > dateTo.Value.Date)
        {
            (dateFrom, dateTo) = (dateTo, dateFrom);
        }

        var (items, totalCount) = await _repository.GetPagedAsync(
            search,
            projectId,
            bankId,
            status,
            dateFrom,
            dateTo,
            page,
            20,
            cancellationToken);
        var model = new ReceiptsIndexViewModel
        {
            Items = items,
            Search = search,
            ProjectId = projectId,
            BankId = bankId,
            Status = status,
            DateFrom = dateFrom?.Date,
            DateTo = dateTo?.Date,
            Page = Math.Max(1, page),
            PageSize = 20,
            TotalCount = totalCount,
            Projects = await GetConfiguredProjectsAsync(cancellationToken),
            Banks = await GetConfiguredBanksAsync(cancellationToken)
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken = default)
    {
        var item = await _repository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        await PopulateRecordExtrasAsync(item, cancellationToken);
        return View(item);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken = default)
    {
        await PopulateLookupsAsync(cancellationToken);
        return View(new BankDetailsFormModel
        {
            ReceiptDate = DateTime.Today,
            InstrumentNo = "0",
            SourceType = "Manual",
            SourceSystem = "Direct",
            AddMethod = "Manual",
            VerificationStatus = "Pending",
            VerificationDataSource = "Manual"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BankDetailsFormModel model, CancellationToken cancellationToken = default)
    {
        model.SourceType = "Manual";
        model.SourceSystem = "Direct";
        model.AddMethod = "Manual";

        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(cancellationToken);
            return View(model);
        }

        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        model.CreatedBy = int.TryParse(userIdClaim, out var parsed) ? parsed : null;

        var id = await _repository.CreateAsync(model, cancellationToken);
        TempData["Success"] = $"Receipt #{id} created successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken = default)
    {
        var item = await _repository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        item.VerificationStatus ??= "Pending";
        item.VerificationLevel ??= "Receipt";
        item.VerificationDataSource ??= "Manual";
        await PopulateRecordExtrasAsync(item, cancellationToken);
        await PopulateLookupsAsync(cancellationToken, item.VerificationDataSource, item.AccountHead, item.EntryType);
        return View(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BankDetailsFormModel model, CancellationToken cancellationToken = default)
    {
        if (id != model.BankDetailsId)
        {
            return BadRequest();
        }

        var before = await _repository.GetByIdAsync(id, cancellationToken);
        if (before is null)
        {
            return NotFound();
        }

        var existing = CloneForEdit(before);
        existing.BankDVerificationId = model.BankDVerificationId ?? existing.BankDVerificationId;
        existing.VerificationStatus = model.VerificationStatus;
        existing.VerificationDataSource = model.VerificationDataSource;
        existing.EntryType = model.EntryType;
        existing.AccountHead = model.AccountHead;
        existing.AllocationInstallmentNo = model.AllocationInstallmentNo;
        existing.VerificationNotes = model.VerificationNotes;
        existing.DSNo = model.DSNo;
        existing.InstrumentNo = model.InstrumentNo;
        existing.ProjectId = model.ProjectId;
        existing.BankAppName = model.BankAppName;
        existing.BankRegNo = model.BankRegNo;
        existing.BankAppNo = model.BankAppNo;

        ModelState.Clear();
        if (string.IsNullOrWhiteSpace(existing.VerificationStatus))
        {
            ModelState.AddModelError(nameof(model.VerificationStatus), "Status is required.");
            await PopulateRecordExtrasAsync(existing, cancellationToken);
            await PopulateLookupsAsync(cancellationToken, existing.VerificationDataSource, existing.AccountHead, existing.EntryType);
            return View(existing);
        }

        if (existing.ProjectId <= 0)
        {
            ModelState.AddModelError(nameof(model.ProjectId), "Project is required.");
            await PopulateRecordExtrasAsync(existing, cancellationToken);
            await PopulateLookupsAsync(cancellationToken, existing.VerificationDataSource, existing.AccountHead, existing.EntryType);
            return View(existing);
        }

        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? userId = int.TryParse(userIdClaim, out var parsed) ? parsed : null;
        var userName = CurrentUserName();

        try
        {
            var (updated, error) = await _repository.UpdateVerificationAsync(existing, userId, cancellationToken);
            if (!updated)
            {
                TempData["Error"] = error ?? "Unable to save verification.";
                await PopulateRecordExtrasAsync(existing, cancellationToken);
                await PopulateLookupsAsync(cancellationToken, existing.VerificationDataSource, existing.AccountHead, existing.EntryType);
                return View(existing);
            }

            var (oldValues, newValues, changedFields) = AuditLogRepository.DiffVerification(before, existing);
            if (changedFields.Count > 0)
            {
                await _auditLogRepository.InsertAsync(
                    "Update",
                    "BankDetails",
                    id.ToString(),
                    $"Modified fields: {string.Join(", ", changedFields)}",
                    oldValues,
                    newValues,
                    userId,
                    userName,
                    cancellationToken);
            }
            else
            {
                await _auditLogRepository.InsertAsync(
                    "Update",
                    "BankDetails",
                    id.ToString(),
                    "Saved with no field changes",
                    null,
                    null,
                    userId,
                    userName,
                    cancellationToken);
            }
        }
        catch (Exception)
        {
            TempData["Error"] = "An unexpected error occurred while saving verification. Please try again.";
            await PopulateRecordExtrasAsync(existing, cancellationToken);
            await PopulateLookupsAsync(cancellationToken, existing.VerificationDataSource, existing.AccountHead, existing.EntryType);
            return View(existing);
        }

        TempData["Success"] = $"Verification for receipt #{id} saved successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public IActionResult ImportExcel()
    {
        return View(new ExcelImportFormModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(104_857_600)]
    [RequestFormLimits(MultipartBodyLengthLimit = 104_857_600)]
    public async Task<IActionResult> ImportExcel(ExcelImportFormModel model, CancellationToken cancellationToken = default)
    {
        if (model.File is null || model.File.Length == 0)
        {
            ModelState.AddModelError(nameof(model.File), "Please choose an Excel file (.xlsx).");
        }
        else
        {
            var ext = Path.GetExtension(model.File.FileName);
            if (!string.Equals(ext, ".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(model.File), "Only .xlsx Excel files are supported.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var stream = model.File!.OpenReadStream();
        var (rows, sheetName, parseError) = _excelImportService.Parse(stream);
        if (!string.IsNullOrWhiteSpace(parseError))
        {
            TempData["Error"] = parseError;
            return View(model);
        }

        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? userId = int.TryParse(userIdClaim, out var parsed) ? parsed : null;
        var userName = User.FindFirstValue(ClaimTypes.GivenName)
            ?? User.Identity?.Name
            ?? "Unknown";

        var result = await _repository.ImportExcelRowsAsync(
            rows,
            model.File.FileName,
            sheetName,
            userId,
            userName,
            cancellationToken);

        if (!result.Success)
        {
            TempData["Error"] = result.Error ?? "Import failed.";
            if (result.Warnings.Count > 0)
            {
                TempData["Warning"] = string.Join(" | ", result.Warnings.Take(5));
            }

            return View(model);
        }

        TempData["Success"] =
            $"Imported {result.ImportedCount} row(s) from '{result.FileName}' (batch #{result.ImportBatchId})."
            + (result.SkippedCount > 0 ? $" Skipped {result.SkippedCount}." : string.Empty);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken = default)
    {
        var item = await _repository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        return View(item);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken = default)
    {
        var attachments = await _attachmentsRepository.GetByBankDetailsIdAsync(id, cancellationToken);
        foreach (var attachment in attachments)
        {
            await _attachmentsRepository.DeleteAsync(attachment.AttachmentId, cancellationToken);
            TryDeleteStoredFile(id, attachment.StoredFileName);
        }

        var deleted = await _repository.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound();
        }

        TempData["Success"] = $"Receipt #{id} deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(20_971_520)]
    [RequestFormLimits(MultipartBodyLengthLimit = 20_971_520)]
    public async Task<IActionResult> UploadAttachment(
        int id,
        byte slotNumber,
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0 || slotNumber is < 1 or > 2)
        {
            return BadRequest();
        }

        var item = await _repository.GetByIdAsync(id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Please choose a file to upload.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (file.Length > 20_971_520)
        {
            TempData["Error"] = "Attachment must be 20 MB or smaller.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedAttachmentExtensions.Contains(extension))
        {
            TempData["Error"] = "Unsupported file type. Allowed: PDF, images, Word, Excel, TXT.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var existing = await _attachmentsRepository.GetBySlotAsync(id, slotNumber, cancellationToken);
        var storedFileName = $"slot{slotNumber}_{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var folder = GetAttachmentFolder(id);
        Directory.CreateDirectory(folder);
        var fullPath = Path.Combine(folder, storedFileName);

        await using (var stream = System.IO.File.Create(fullPath))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? userId = int.TryParse(userIdClaim, out var parsed) ? parsed : null;
        var userName = CurrentUserName();
        var originalFileName = Path.GetFileName(file.FileName);

        try
        {
            await _attachmentsRepository.UpsertAsync(new BankDetailsAttachment
            {
                BankDetailsId = id,
                SlotNumber = slotNumber,
                OriginalFileName = originalFileName,
                StoredFileName = storedFileName,
                ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
                FileSizeBytes = file.Length,
                UploadedBy = userId
            }, cancellationToken);

            if (existing is not null)
            {
                TryDeleteStoredFile(id, existing.StoredFileName);
            }

            var oldValues = existing is null
                ? null
                : new Dictionary<string, string?>
                {
                    [$"Attachment {slotNumber}"] = existing.OriginalFileName
                };
            var newValues = new Dictionary<string, string?>
            {
                [$"Attachment {slotNumber}"] = originalFileName
            };

            await _auditLogRepository.InsertAsync(
                existing is null ? "AttachmentUpload" : "AttachmentReplace",
                "BankDetails",
                id.ToString(),
                existing is null
                    ? $"Uploaded attachment {slotNumber}: {originalFileName}"
                    : $"Replaced attachment {slotNumber}: {existing.OriginalFileName} → {originalFileName}",
                oldValues,
                newValues,
                userId,
                userName,
                cancellationToken);

            TempData["Success"] = $"Attachment {slotNumber} saved successfully.";
            TempData["ActiveTab"] = "attachments";
        }
        catch
        {
            TryDeleteStoredFile(id, storedFileName);
            TempData["Error"] = "Unable to save attachment. Please try again.";
        }

        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAttachment(
        int id,
        int attachmentId,
        CancellationToken cancellationToken = default)
    {
        var attachment = await _attachmentsRepository.GetByIdAsync(attachmentId, cancellationToken);
        if (attachment is null || attachment.BankDetailsId != id)
        {
            return NotFound();
        }

        await _attachmentsRepository.DeleteAsync(attachmentId, cancellationToken);
        TryDeleteStoredFile(id, attachment.StoredFileName);

        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? userId = int.TryParse(userIdClaim, out var parsed) ? parsed : null;
        await _auditLogRepository.InsertAsync(
            "AttachmentDelete",
            "BankDetails",
            id.ToString(),
            $"Removed attachment {attachment.SlotNumber}: {attachment.OriginalFileName}",
            new Dictionary<string, string?> { [$"Attachment {attachment.SlotNumber}"] = attachment.OriginalFileName },
            new Dictionary<string, string?> { [$"Attachment {attachment.SlotNumber}"] = null },
            userId,
            CurrentUserName(),
            cancellationToken);

        TempData["Success"] = $"Attachment {attachment.SlotNumber} removed.";
        TempData["ActiveTab"] = "attachments";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadAttachment(
        int id,
        int attachmentId,
        CancellationToken cancellationToken = default)
    {
        var attachment = await _attachmentsRepository.GetByIdAsync(attachmentId, cancellationToken);
        if (attachment is null || attachment.BankDetailsId != id)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(GetAttachmentFolder(id), attachment.StoredFileName);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
            ? "application/octet-stream"
            : attachment.ContentType;
        return PhysicalFile(fullPath, contentType, attachment.OriginalFileName);
    }

    [HttpGet]
    public async Task<IActionResult> ViewAttachment(
        int id,
        int attachmentId,
        CancellationToken cancellationToken = default)
    {
        var attachment = await _attachmentsRepository.GetByIdAsync(attachmentId, cancellationToken);
        if (attachment is null || attachment.BankDetailsId != id)
        {
            return NotFound();
        }

        var fullPath = Path.Combine(GetAttachmentFolder(id), attachment.StoredFileName);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
            ? "application/octet-stream"
            : attachment.ContentType;
        return PhysicalFile(fullPath, contentType);
    }

    private string GetAttachmentFolder(int bankDetailsId)
    {
        return Path.Combine(_environment.ContentRootPath, "App_Data", "attachments", bankDetailsId.ToString());
    }

    private void TryDeleteStoredFile(int bankDetailsId, string storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
        {
            return;
        }

        try
        {
            var fullPath = Path.Combine(GetAttachmentFolder(bankDetailsId), storedFileName);
            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }
        catch
        {
            // Best-effort cleanup; DB row is source of truth for presence.
        }
    }

    private async Task PopulateRecordExtrasAsync(
        BankDetailsFormModel item,
        CancellationToken cancellationToken)
    {
        item.Attachments = await _attachmentsRepository.GetByBankDetailsIdAsync(item.BankDetailsId, cancellationToken);
        item.ModificationLogs = await _auditLogRepository.GetByRecordAsync(
            "BankDetails",
            item.BankDetailsId.ToString(),
            cancellationToken);
    }

    private string CurrentUserName()
        => User.FindFirstValue(ClaimTypes.GivenName)
           ?? User.Identity?.Name
           ?? "Unknown";

    private static BankDetailsFormModel CloneForEdit(BankDetailsFormModel source)
        => new()
        {
            BankDetailsId = source.BankDetailsId,
            ProjectId = source.ProjectId,
            ReceiptDate = source.ReceiptDate,
            BankId = source.BankId,
            AccountNo = source.AccountNo,
            BankRegNo = source.BankRegNo,
            BankProjectName = source.BankProjectName,
            BankAppName = source.BankAppName,
            BankAppNo = source.BankAppNo,
            AccountRefNo = source.AccountRefNo,
            DSNo = source.DSNo,
            ChallanNo = source.ChallanNo,
            InstrumentNo = source.InstrumentNo,
            Debit = source.Debit,
            Credit = source.Credit,
            Description = source.Description,
            Remarks = source.Remarks,
            SourceType = source.SourceType,
            SourceSystem = source.SourceSystem,
            ProjectName = source.ProjectName,
            BankName = source.BankName,
            VerificationStatus = source.VerificationStatus,
            CreatedAt = source.CreatedAt,
            UpdatedAt = source.UpdatedAt,
            CreatedBy = source.CreatedBy,
            CreatedByName = source.CreatedByName,
            AddMethod = source.AddMethod,
            BankDVerificationId = source.BankDVerificationId,
            VerificationLevel = source.VerificationLevel,
            AllocationAccRefNo = source.AllocationAccRefNo,
            AllocationInstallmentNo = source.AllocationInstallmentNo,
            VerificationDataSource = source.VerificationDataSource,
            EntryType = source.EntryType,
            AccountHead = source.AccountHead,
            VerifiedBy = source.VerifiedBy,
            VerifiedByName = source.VerifiedByName,
            VerifiedAt = source.VerifiedAt,
            VerificationNotes = source.VerificationNotes,
            ExtractedRefs = source.ExtractedRefs,
            CaseId = source.CaseId
        };

    private async Task PopulateLookupsAsync(
        CancellationToken cancellationToken,
        string? currentVerificationSource = null,
        string? currentAccountHead = null,
        string? currentEntryType = null)
    {
        var projects = await GetConfiguredProjectsAsync(cancellationToken);
        var banks = await GetConfiguredBanksAsync(cancellationToken);
        var verificationSources = (await _configurationsRepository.GetListValuesByKeyAsync(
            "VerificationSource",
            cancellationToken)).ToList();
        var accountHeads = (await _configurationsRepository.GetListValuesByKeyAsync(
            "AccountHeads",
            cancellationToken)).ToList();
        var entryTypes = (await _configurationsRepository.GetListValuesByKeyAsync(
            "EntryType",
            cancellationToken)).ToList();

        if (!string.IsNullOrWhiteSpace(currentVerificationSource)
            && !verificationSources.Contains(currentVerificationSource, StringComparer.OrdinalIgnoreCase))
        {
            verificationSources.Insert(0, currentVerificationSource.Trim());
        }

        if (!string.IsNullOrWhiteSpace(currentAccountHead)
            && !accountHeads.Contains(currentAccountHead, StringComparer.OrdinalIgnoreCase))
        {
            accountHeads.Insert(0, currentAccountHead.Trim());
        }

        if (!string.IsNullOrWhiteSpace(currentEntryType)
            && !entryTypes.Contains(currentEntryType, StringComparer.OrdinalIgnoreCase))
        {
            entryTypes.Insert(0, currentEntryType.Trim());
        }

        ViewBag.Projects = new SelectList(projects, nameof(LookupItem.Id), nameof(LookupItem.Name));
        ViewBag.Banks = new SelectList(banks, nameof(LookupItem.Id), nameof(LookupItem.Name));
        ViewBag.VerificationSources = new SelectList(verificationSources);
        ViewBag.AccountHeads = new SelectList(accountHeads);
        ViewBag.EntryTypes = new SelectList(entryTypes);
    }

    private async Task<IReadOnlyList<LookupItem>> GetConfiguredBanksAsync(CancellationToken cancellationToken)
    {
        var bankNames = await _configurationsRepository.GetListValuesByKeyAsync("Banks", cancellationToken);
        if (bankNames.Count == 0)
        {
            return await _repository.GetBanksAsync(cancellationToken);
        }

        return await _repository.GetBanksFromConfigNamesAsync(bankNames, cancellationToken);
    }

    private async Task<IReadOnlyList<LookupItem>> GetConfiguredProjectsAsync(CancellationToken cancellationToken)
    {
        var projectNames = await _configurationsRepository.GetListValuesByKeyAsync("Projects", cancellationToken);
        if (projectNames.Count == 0)
        {
            return await _repository.GetProjectsAsync(cancellationToken);
        }

        return await _repository.GetProjectsFromConfigNamesAsync(projectNames, cancellationToken);
    }
}
