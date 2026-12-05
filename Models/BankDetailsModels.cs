using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Recipts_Verification.Models;

public class BankDetailsListItem
{
    public int BankDetailsId { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public string? ProjectName { get; set; }
    public string? BankName { get; set; }
    public string? AccountNo { get; set; }
    public string? AccountRefNo { get; set; }
    public string? BankRegNo { get; set; }
    public string? BankAppName { get; set; }
    public string? ChallanNo { get; set; }
    public string InstrumentNo { get; set; } = "0";
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public string? VerificationStatus { get; set; }
}

public class BankDetailsFormModel
{
    public int BankDetailsId { get; set; }

    [Required]
    [Display(Name = "Project")]
    public int ProjectId { get; set; }

    [Display(Name = "Receipt Date")]
    [DataType(DataType.Date)]
    public DateTime? ReceiptDate { get; set; }

    [Display(Name = "Bank")]
    public int? BankId { get; set; }

    [Display(Name = "Account No")]
    [StringLength(50)]
    public string? AccountNo { get; set; }

    [Display(Name = "Bank Reg No")]
    [StringLength(50)]
    public string? BankRegNo { get; set; }

    [Display(Name = "Bank Project Name")]
    [StringLength(200)]
    public string? BankProjectName { get; set; }

    [Display(Name = "Applicant Name")]
    [StringLength(200)]
    public string? BankAppName { get; set; }

    [Display(Name = "App No")]
    [StringLength(100)]
    public string? BankAppNo { get; set; }

    [Display(Name = "Account Ref No")]
    [StringLength(50)]
    public string? AccountRefNo { get; set; }

    [Display(Name = "DS No")]
    [StringLength(50)]
    public string? DSNo { get; set; }

    [Display(Name = "Challan No")]
    [StringLength(50)]
    public string? ChallanNo { get; set; }

    [Required]
    [Display(Name = "Instrument No")]
    [StringLength(50)]
    public string InstrumentNo { get; set; } = "0";

    [Required]
    public decimal Debit { get; set; }

    [Required]
    public decimal Credit { get; set; }

    public string? Description { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

    [Required]
    [Display(Name = "Source Type")]
    [StringLength(20)]
    public string SourceType { get; set; } = "Direct";

    [Display(Name = "Source System")]
    [StringLength(30)]
    public string SourceSystem { get; set; } = "Direct";

    public string? ProjectName { get; set; }
    public string? BankName { get; set; }
    public string? VerificationStatus { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public int? CreatedBy { get; set; }
    public string? CreatedByName { get; set; }

    [Display(Name = "Add Method")]
    [StringLength(200)]
    public string? AddMethod { get; set; }

    public string AddMethodDisplay
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(AddMethod))
            {
                return AddMethod;
            }

            if (string.Equals(SourceType, "Excel", StringComparison.OrdinalIgnoreCase))
            {
                var who = string.IsNullOrWhiteSpace(CreatedByName) ? "Unknown" : CreatedByName;
                return $"Import By {who}, {CreatedAt:dd-MMM-yyyy}";
            }

            return "Manual";
        }
    }

    // Verification By Audit
    public int? BankDVerificationId { get; set; }
    public string? VerificationLevel { get; set; }
    public string? AllocationAccRefNo { get; set; }

    [Display(Name = "Installment No")]
    [StringLength(50)]
    public string? AllocationInstallmentNo { get; set; }

    [Display(Name = "Verification Source")]
    [StringLength(100)]
    public string? VerificationDataSource { get; set; }

    [Display(Name = "Entry Type")]
    [StringLength(50)]
    public string? EntryType { get; set; }

    [Display(Name = "Account Head")]
    [StringLength(50)]
    public string? AccountHead { get; set; }

    public int? VerifiedBy { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? VerifiedAt { get; set; }

    [Display(Name = "Comments")]
    [StringLength(1000)]
    public string? VerificationNotes { get; set; }
    public string? ExtractedRefs { get; set; }
    public int? CaseId { get; set; }

    public IReadOnlyList<BankDetailsAttachment> Attachments { get; set; } = Array.Empty<BankDetailsAttachment>();
    public IReadOnlyList<AuditLogItem> ModificationLogs { get; set; } = Array.Empty<AuditLogItem>();
}

public class BankDetailsAttachment
{
    public int AttachmentId { get; set; }
    public int BankDetailsId { get; set; }
    public byte SlotNumber { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string? ContentType { get; set; }
    public long FileSizeBytes { get; set; }
    public int? UploadedBy { get; set; }
    public string? UploadedByName { get; set; }
    public DateTime UploadedAt { get; set; }
}

public class AttachmentUploadFormModel
{
    public int BankDetailsId { get; set; }
    public byte SlotNumber { get; set; }

    [Required]
    public IFormFile? File { get; set; }
}

public class ReceiptsIndexViewModel
{
    public IReadOnlyList<BankDetailsListItem> Items { get; set; } = Array.Empty<BankDetailsListItem>();
    public string? Search { get; set; }
    public int? ProjectId { get; set; }
    public int? BankId { get; set; }
    public string? Status { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages => PageSize <= 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public IReadOnlyList<LookupItem> Projects { get; set; } = Array.Empty<LookupItem>();
    public IReadOnlyList<LookupItem> Banks { get; set; } = Array.Empty<LookupItem>();
}

public class LookupItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
