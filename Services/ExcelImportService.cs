using ClosedXML.Excel;
using Recipts_Verification.Models;

namespace Recipts_Verification.Services;

public class ExcelImportService
{
    private static readonly Dictionary<string, string[]> HeaderAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ValueDate"] = ["value date", "valuedate", "date"],
        ["BrCode"] = ["br. code", "br code", "branch code"],
        ["BranchName"] = ["branch name"],
        ["RegNo"] = ["reg no", "regno", "registration no"],
        ["ApplicationNo"] = ["application no", "applicationno", "app no", "appno"],
        ["ChallanNo"] = ["challan no", "challanno"],
        ["CustomerName"] = ["customer name", "name"],
        ["InstrumentNo"] = ["cheque inst. no.", "cheque inst. no", "cheque inst no", "instrument no", "cheque no"],
        ["PayOrderNo"] = ["payorder no", "pay order no", "payorder"],
        ["TxnRef"] = ["txn ref/ seq no", "txn ref/seq no", "txn ref", "seq no"],
        ["Debit"] = ["debit"],
        ["Credit"] = ["credit"],
        ["BankName"] = ["bank name"],
        ["AccountNo"] = ["acct no", "account no", "acctno"],
        ["Project"] = ["project"],
        ["DataName"] = ["name of data", "name of data "],
        ["Narration1"] = ["narraction 1", "narration 1"],
        ["Narration2"] = ["narration 2"],
        ["Narration3"] = ["narration 3"],
        ["Narration4"] = ["narration 4"],
        ["Narration5"] = ["narration 5"]
    };

    public (IReadOnlyList<ExcelImportRow> Rows, string SheetName, string? Error) Parse(Stream stream)
    {
        try
        {
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault()
                ?? throw new InvalidOperationException("Excel file has no worksheets.");

            var used = worksheet.RangeUsed();
            if (used is null)
            {
                return (Array.Empty<ExcelImportRow>(), worksheet.Name, "The Excel sheet is empty.");
            }

            var headerRow = used.FirstRow();
            var map = BuildHeaderMap(headerRow);
            if (!map.ContainsKey("ValueDate") && !map.ContainsKey("Credit") && !map.ContainsKey("Debit"))
            {
                return (Array.Empty<ExcelImportRow>(), worksheet.Name,
                    "Could not find expected columns. Required headers include Value Date, Debit/Credit, Customer Name, etc.");
            }

            var rows = new List<ExcelImportRow>();
            foreach (var row in used.RowsUsed().Skip(1))
            {
                var parsed = MapRow(row, map);
                if (IsBlank(parsed))
                {
                    continue;
                }

                rows.Add(parsed);
            }

            return (rows, worksheet.Name, null);
        }
        catch (Exception ex)
        {
            return (Array.Empty<ExcelImportRow>(), string.Empty, $"Unable to read Excel file: {ex.Message}");
        }
    }

    private static Dictionary<string, int> BuildHeaderMap(IXLRangeRow headerRow)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in headerRow.CellsUsed())
        {
            var raw = NormalizeHeader(cell.GetString());
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            foreach (var (key, aliases) in HeaderAliases)
            {
                if (aliases.Any(a => NormalizeHeader(a) == raw))
                {
                    map[key] = cell.Address.ColumnNumber;
                    break;
                }
            }
        }

        return map;
    }

    private static ExcelImportRow MapRow(IXLRangeRow row, Dictionary<string, int> map)
    {
        var narrations = new[]
        {
            GetString(row, map, "Narration1"),
            GetString(row, map, "Narration2"),
            GetString(row, map, "Narration3"),
            GetString(row, map, "Narration4"),
            GetString(row, map, "Narration5")
        };

        var descriptionParts = narrations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .ToList();

        var dataName = GetString(row, map, "DataName");
        if (!string.IsNullOrWhiteSpace(dataName))
        {
            descriptionParts.Insert(0, dataName.Trim());
        }

        var instrument = FirstNonEmpty(GetString(row, map, "InstrumentNo"), GetString(row, map, "PayOrderNo")) ?? "0";

        return new ExcelImportRow
        {
            ReceiptDate = GetDate(row, map, "ValueDate"),
            BranchCode = GetString(row, map, "BrCode"),
            BranchName = GetString(row, map, "BranchName"),
            RegNo = GetString(row, map, "RegNo"),
            ApplicationNo = GetString(row, map, "ApplicationNo"),
            ChallanNo = GetString(row, map, "ChallanNo"),
            CustomerName = GetString(row, map, "CustomerName"),
            InstrumentNo = Truncate(instrument, 50),
            PayOrderNo = GetString(row, map, "PayOrderNo"),
            TxnRef = GetString(row, map, "TxnRef"),
            Debit = GetDecimal(row, map, "Debit"),
            Credit = GetDecimal(row, map, "Credit"),
            BankName = GetString(row, map, "BankName"),
            AccountNo = Truncate(GetString(row, map, "AccountNo"), 50),
            ProjectName = GetString(row, map, "Project"),
            DataName = dataName,
            Description = Truncate(string.Join(" | ", descriptionParts), 4000)
        };
    }

    private static bool IsBlank(ExcelImportRow row)
    {
        return row.ReceiptDate is null
               && row.Debit == 0
               && row.Credit == 0
               && string.IsNullOrWhiteSpace(row.CustomerName)
               && string.IsNullOrWhiteSpace(row.RegNo)
               && string.IsNullOrWhiteSpace(row.ApplicationNo)
               && string.IsNullOrWhiteSpace(row.ChallanNo)
               && string.IsNullOrWhiteSpace(row.TxnRef);
    }

    private static string NormalizeHeader(string value)
        => string.Join(' ', value.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string? GetString(IXLRangeRow row, Dictionary<string, int> map, string key)
    {
        if (!map.TryGetValue(key, out var col))
        {
            return null;
        }

        var cell = row.Cell(col);
        if (cell.IsEmpty())
        {
            return null;
        }

        var text = cell.GetFormattedString()?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            text = cell.GetValue<string>()?.Trim();
        }

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static DateTime? GetDate(IXLRangeRow row, Dictionary<string, int> map, string key)
    {
        if (!map.TryGetValue(key, out var col))
        {
            return null;
        }

        var cell = row.Cell(col);
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.TryGetValue(out DateTime dt))
        {
            return dt.Date;
        }

        var text = cell.GetString();
        return DateTime.TryParse(text, out var parsed) ? parsed.Date : null;
    }

    private static decimal GetDecimal(IXLRangeRow row, Dictionary<string, int> map, string key)
    {
        if (!map.TryGetValue(key, out var col))
        {
            return 0m;
        }

        var cell = row.Cell(col);
        if (cell.IsEmpty())
        {
            return 0m;
        }

        if (cell.TryGetValue(out double number))
        {
            return Convert.ToDecimal(number);
        }

        var text = cell.GetString()?.Replace(",", "").Trim();
        return decimal.TryParse(text, out var parsed) ? parsed : 0m;
    }

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        value = value.Trim();
        return value.Length <= max ? value : value[..max];
    }
}
