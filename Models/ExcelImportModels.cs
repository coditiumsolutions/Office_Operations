using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Recipts_Verification.Models;

public class ExcelImportFormModel
{
    [Required(ErrorMessage = "Please choose an Excel file (.xlsx).")]
    [Display(Name = "Excel File")]
    public IFormFile? File { get; set; }
}

public class ExcelImportResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public int ImportBatchId { get; set; }
    public int ImportedCount { get; set; }
    public int SkippedCount { get; set; }
    public string? FileName { get; set; }
    public string? SheetName { get; set; }
    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();
}

public class ExcelImportRow
{
    public DateTime? ReceiptDate { get; set; }
    public string? BranchCode { get; set; }
    public string? BranchName { get; set; }
    public string? RegNo { get; set; }
    public string? ApplicationNo { get; set; }
    public string? ChallanNo { get; set; }
    public string? CustomerName { get; set; }
    public string? InstrumentNo { get; set; }
    public string? PayOrderNo { get; set; }
    public string? TxnRef { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string? BankName { get; set; }
    public string? AccountNo { get; set; }
    public string? ProjectName { get; set; }
    public string? DataName { get; set; }
    public string? Description { get; set; }
}
