using Microsoft.Data.SqlClient;
using Recipts_Verification.Models;

namespace Recipts_Verification.Data;

public class BankDetailsRepository
{
    private readonly SqlConnectionFactory _connectionFactory;

    public BankDetailsRepository(SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<(IReadOnlyList<BankDetailsListItem> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int? projectId,
        int? bankId,
        string? status,
        DateTime? dateFrom,
        DateTime? dateTo,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 100);
        var offset = (page - 1) * pageSize;

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var where = new List<string> { "1 = 1" };
        var parameters = new List<SqlParameter>();

        if (!string.IsNullOrWhiteSpace(search))
        {
            where.Add(@"(
                bd.AccountRefNo LIKE @Search OR
                bd.BankRegNo LIKE @Search OR
                bd.BankAppName LIKE @Search OR
                bd.BankAppNo LIKE @Search OR
                bd.ChallanNo LIKE @Search OR
                bd.InstrumentNo LIKE @Search OR
                bd.AccountNo LIKE @Search OR
                bd.DSNo LIKE @Search OR
                CAST(bd.BankDetailsId AS nvarchar(20)) LIKE @Search
            )");
            parameters.Add(new SqlParameter("@Search", $"%{search.Trim()}%"));
        }

        if (projectId is > 0)
        {
            where.Add("bd.ProjectId = @ProjectId");
            parameters.Add(new SqlParameter("@ProjectId", projectId.Value));
        }

        if (bankId is > 0)
        {
            where.Add("bd.BankId = @BankId");
            parameters.Add(new SqlParameter("@BankId", bankId.Value));
        }

        if (dateFrom.HasValue)
        {
            where.Add("bd.ReceiptDate >= @DateFrom");
            parameters.Add(new SqlParameter("@DateFrom", dateFrom.Value.Date));
        }

        if (dateTo.HasValue)
        {
            where.Add("bd.ReceiptDate < @DateToExclusive");
            parameters.Add(new SqlParameter("@DateToExclusive", dateTo.Value.Date.AddDays(1)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (string.Equals(status, "Unverified", StringComparison.OrdinalIgnoreCase))
            {
                where.Add("(v.Status IS NULL OR v.Status IN (N'Pending', N'OnHold', N'Rejected'))");
            }
            else
            {
                where.Add("v.Status = @Status");
                parameters.Add(new SqlParameter("@Status", status.Trim()));
            }
        }

        var whereSql = string.Join(" AND ", where);

        var countSql = $@"
SELECT COUNT(1)
FROM dbo.BankDetails bd
LEFT JOIN dbo.Banks b ON bd.BankId = b.BankId
LEFT JOIN dbo.Projects p ON bd.ProjectId = p.ProjectId
OUTER APPLY (
    SELECT TOP 1 Status
    FROM dbo.BankDVerification bv
    WHERE bv.BankDetailsId = bd.BankDetailsId
    ORDER BY bv.BankDVerificationId DESC
) v
WHERE {whereSql};";

        await using (var countCmd = new SqlCommand(countSql, connection))
        {
            countCmd.Parameters.AddRange(parameters.Select(CloneParameter).ToArray());
            var total = Convert.ToInt32(await countCmd.ExecuteScalarAsync(cancellationToken));

            var listSql = $@"
SELECT
    bd.BankDetailsId,
    bd.ReceiptDate,
    p.ProjectName,
    b.BankName,
    bd.AccountNo,
    bd.AccountRefNo,
    bd.BankRegNo,
    bd.BankAppName,
    bd.ChallanNo,
    bd.InstrumentNo,
    bd.Debit,
    bd.Credit,
    bd.SourceType,
    v.Status AS VerificationStatus
FROM dbo.BankDetails bd
LEFT JOIN dbo.Banks b ON bd.BankId = b.BankId
LEFT JOIN dbo.Projects p ON bd.ProjectId = p.ProjectId
OUTER APPLY (
    SELECT TOP 1 Status
    FROM dbo.BankDVerification bv
    WHERE bv.BankDetailsId = bd.BankDetailsId
    ORDER BY bv.BankDVerificationId DESC
) v
WHERE {whereSql}
ORDER BY bd.ReceiptDate DESC, bd.BankDetailsId DESC
OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

            await using var listCmd = new SqlCommand(listSql, connection);
            listCmd.Parameters.AddRange(parameters.Select(CloneParameter).ToArray());
            listCmd.Parameters.Add(new SqlParameter("@Offset", offset));
            listCmd.Parameters.Add(new SqlParameter("@PageSize", pageSize));

            var items = new List<BankDetailsListItem>();
            await using var reader = await listCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(MapListItem(reader));
            }

            return (items, total);
        }
    }

    public async Task<BankDetailsFormModel?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT
    bd.BankDetailsId,
    bd.ProjectId,
    bd.ReceiptDate,
    bd.BankId,
    bd.AccountNo,
    bd.BankRegNo,
    bd.BankProjectName,
    bd.BankAppName,
    bd.BankAppNo,
    bd.AccountRefNo,
    bd.DSNo,
    bd.ChallanNo,
    bd.InstrumentNo,
    bd.Debit,
    bd.Credit,
    bd.Description,
    bd.Remarks,
    bd.SourceType,
    bd.SourceSystem,
    bd.CreatedAt,
    bd.UpdatedAt,
    bd.CreatedBy,
    bd.AddMethod,
    p.ProjectName,
    b.BankName,
    cu.DisplayName AS CreatedByName,
    v.BankDVerificationId,
    v.VerificationLevel,
    v.AllocationAccRefNo,
    v.AllocationInstallmentNo,
    v.Status AS VerificationStatus,
    v.DataSource AS VerificationDataSource,
    v.EntryType,
    v.AccountHead,
    v.VerifiedBy,
    vu.DisplayName AS VerifiedByName,
    v.VerifiedAt,
    v.Notes AS VerificationNotes,
    v.ExtractedRefs,
    v.CaseId
FROM dbo.BankDetails bd
LEFT JOIN dbo.Banks b ON bd.BankId = b.BankId
LEFT JOIN dbo.Projects p ON bd.ProjectId = p.ProjectId
LEFT JOIN dbo.Users cu ON bd.CreatedBy = cu.UserId
OUTER APPLY (
    SELECT TOP 1
        bv.BankDVerificationId,
        bv.VerificationLevel,
        bv.AllocationAccRefNo,
        bv.AllocationInstallmentNo,
        bv.Status,
        bv.DataSource,
        bv.EntryType,
        bv.AccountHead,
        bv.VerifiedBy,
        bv.VerifiedAt,
        bv.Notes,
        bv.ExtractedRefs,
        bv.CaseId
    FROM dbo.BankDVerification bv
    WHERE bv.BankDetailsId = bd.BankDetailsId
    ORDER BY bv.BankDVerificationId DESC
) v
LEFT JOIN dbo.Users vu ON v.VerifiedBy = vu.UserId
WHERE bd.BankDetailsId = @Id;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@Id", id));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return MapForm(reader);
    }

    public async Task<int> CreateAsync(BankDetailsFormModel model, CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO dbo.BankDetails (
    ProjectId, ReceiptDate, BankId, AccountNo, BankRegNo, BankProjectName, BankAppName, BankAppNo,
    AccountRefNo, DSNo, ChallanNo, InstrumentNo, Debit, Credit, Description, Remarks,
    SourceType, SourceSystem, CreatedBy, AddMethod
)
OUTPUT INSERTED.BankDetailsId
VALUES (
    @ProjectId, @ReceiptDate, @BankId, @AccountNo, @BankRegNo, @BankProjectName, @BankAppName, @BankAppNo,
    @AccountRefNo, @DSNo, @ChallanNo, @InstrumentNo, @Debit, @Credit, @Description, @Remarks,
    @SourceType, @SourceSystem, @CreatedBy, @AddMethod
);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await SetBankDetailsWriteBypassAsync(connection, tx, enabled: true, cancellationToken);
            await using var cmd = new SqlCommand(sql, connection, tx);
            AddWriteParameters(cmd, model);
            cmd.Parameters.Add(new SqlParameter("@CreatedBy", (object?)model.CreatedBy ?? DBNull.Value));
            cmd.Parameters.Add(new SqlParameter("@AddMethod",
                string.IsNullOrWhiteSpace(model.AddMethod) ? "Manual" : model.AddMethod.Trim()));
            var id = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
            await SetBankDetailsWriteBypassAsync(connection, tx, enabled: false, cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return id;
        }
        catch
        {
            try { await SetBankDetailsWriteBypassAsync(connection, tx, enabled: false, cancellationToken); } catch { /* ignore */ }
            try { await tx.RollbackAsync(cancellationToken); } catch { /* ignore */ }
            throw;
        }
    }

    public async Task<bool> UpdateAsync(BankDetailsFormModel model, CancellationToken cancellationToken = default)
    {
        const string sql = @"
UPDATE dbo.BankDetails
SET
    ProjectId = @ProjectId,
    ReceiptDate = @ReceiptDate,
    BankId = @BankId,
    AccountNo = @AccountNo,
    BankRegNo = @BankRegNo,
    BankProjectName = @BankProjectName,
    BankAppName = @BankAppName,
    BankAppNo = @BankAppNo,
    AccountRefNo = @AccountRefNo,
    DSNo = @DSNo,
    ChallanNo = @ChallanNo,
    InstrumentNo = @InstrumentNo,
    Debit = @Debit,
    Credit = @Credit,
    Description = @Description,
    Remarks = @Remarks,
    SourceType = @SourceType,
    SourceSystem = @SourceSystem,
    UpdatedAt = SYSUTCDATETIME()
WHERE BankDetailsId = @BankDetailsId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        AddWriteParameters(cmd, model);
        cmd.Parameters.Add(new SqlParameter("@BankDetailsId", model.BankDetailsId));
        return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<(bool Success, string? Error)> UpdateVerificationAsync(
        BankDetailsFormModel model,
        int? verifiedByUserId,
        CancellationToken cancellationToken = default)
    {
        var allowedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Pending", "Verified", "OnHold", "Rejected" };

        var status = string.IsNullOrWhiteSpace(model.VerificationStatus) ? "Pending" : model.VerificationStatus.Trim();
        if (!allowedStatuses.Contains(status))
        {
            status = "Pending";
        }

        // Keep Receipt level so CK_BankDVerification_Target stays valid without AllocationAccRefNo.
        var level = "Receipt";
        var dataSource = string.IsNullOrWhiteSpace(model.VerificationDataSource) ? "Manual" : model.VerificationDataSource.Trim();
        var isVerified = string.Equals(status, "Verified", StringComparison.OrdinalIgnoreCase);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await SetBankDetailsWriteBypassAsync(connection, tx, enabled: true, cancellationToken);

            const string updateBankSql = @"
UPDATE dbo.BankDetails
SET
    ProjectId = @ProjectId,
    DSNo = @DSNo,
    InstrumentNo = @InstrumentNo,
    BankAppName = @BankAppName,
    BankRegNo = @BankRegNo,
    BankAppNo = @BankAppNo,
    UpdatedAt = SYSUTCDATETIME(),
    UpdatedBy = @UpdatedBy
WHERE BankDetailsId = @BankDetailsId;";

            await using (var bankCmd = new SqlCommand(updateBankSql, connection, tx))
            {
                bankCmd.Parameters.Add(new SqlParameter("@BankDetailsId", model.BankDetailsId));
                bankCmd.Parameters.Add(new SqlParameter("@ProjectId", model.ProjectId));
                bankCmd.Parameters.Add(new SqlParameter("@DSNo", (object?)model.DSNo ?? DBNull.Value));
                bankCmd.Parameters.Add(new SqlParameter("@InstrumentNo", string.IsNullOrWhiteSpace(model.InstrumentNo) ? "0" : model.InstrumentNo.Trim()));
                bankCmd.Parameters.Add(new SqlParameter("@BankAppName", (object?)model.BankAppName ?? DBNull.Value));
                bankCmd.Parameters.Add(new SqlParameter("@BankRegNo", (object?)model.BankRegNo ?? DBNull.Value));
                bankCmd.Parameters.Add(new SqlParameter("@BankAppNo", (object?)model.BankAppNo ?? DBNull.Value));
                bankCmd.Parameters.Add(new SqlParameter("@UpdatedBy", (object?)verifiedByUserId ?? DBNull.Value));
                var bankRows = await bankCmd.ExecuteNonQueryAsync(cancellationToken);
                if (bankRows == 0)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return (false, "Receipt was not found or could not be updated.");
                }
            }

            await SetBankDetailsWriteBypassAsync(connection, tx, enabled: false, cancellationToken);

            if (model.BankDVerificationId is > 0)
            {
                const string updateSql = @"
UPDATE dbo.BankDVerification
SET
    VerificationLevel = @VerificationLevel,
    AllocationAccRefNo = @AllocationAccRefNo,
    AllocationInstallmentNo = @AllocationInstallmentNo,
    Status = @Status,
    DataSource = @DataSource,
    EntryType = @EntryType,
    AccountHead = @AccountHead,
    VerifiedBy = @VerifiedBy,
    VerifiedAt = @VerifiedAt,
    Notes = @Notes,
    ExtractedRefs = @ExtractedRefs,
    CaseId = @CaseId,
    UpdatedAt = SYSUTCDATETIME(),
    UpdatedBy = @UpdatedBy
WHERE BankDVerificationId = @BankDVerificationId
  AND BankDetailsId = @BankDetailsId;";

                await using var updateCmd = new SqlCommand(updateSql, connection, tx);
                AddVerificationParameters(updateCmd, model, status, level, dataSource, verifiedByUserId, isVerified);
                updateCmd.Parameters.Add(new SqlParameter("@BankDVerificationId", model.BankDVerificationId.Value));
                updateCmd.Parameters.Add(new SqlParameter("@UpdatedBy", (object?)verifiedByUserId ?? DBNull.Value));
                var ok = await updateCmd.ExecuteNonQueryAsync(cancellationToken) > 0;
                if (!ok)
                {
                    await tx.RollbackAsync(cancellationToken);
                    return (false, "Verification record was not found or could not be updated.");
                }

                await tx.CommitAsync(cancellationToken);
                return (true, null);
            }

            const string insertSql = @"
INSERT INTO dbo.BankDVerification (
    VerificationLevel, BankDetailsId, AllocationAccRefNo, AllocationInstallmentNo,
    Status, DataSource, EntryType, AccountHead, VerifiedBy, VerifiedAt, Notes, ExtractedRefs, CaseId, UpdatedBy
)
VALUES (
    @VerificationLevel, @BankDetailsId, @AllocationAccRefNo, @AllocationInstallmentNo,
    @Status, @DataSource, @EntryType, @AccountHead, @VerifiedBy, @VerifiedAt, @Notes, @ExtractedRefs, @CaseId, @UpdatedBy
);";

            await using var insertCmd = new SqlCommand(insertSql, connection, tx);
            AddVerificationParameters(insertCmd, model, status, level, dataSource, verifiedByUserId, isVerified);
            insertCmd.Parameters.Add(new SqlParameter("@UpdatedBy", (object?)verifiedByUserId ?? DBNull.Value));
            await insertCmd.ExecuteNonQueryAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return (true, null);
        }
        catch (SqlException ex)
        {
            try
            {
                await SetBankDetailsWriteBypassAsync(connection, tx, enabled: false, cancellationToken);
            }
            catch
            {
                // Ignore bypass cleanup failures during error handling.
            }

            try
            {
                await tx.RollbackAsync(cancellationToken);
            }
            catch
            {
                // Transaction may already be aborted by the trigger.
            }

            return (false, FormatSqlError(ex));
        }
        catch (Exception)
        {
            try
            {
                await tx.RollbackAsync(cancellationToken);
            }
            catch
            {
                // Transaction may already be aborted.
            }

            return (false, "An unexpected error occurred while saving verification. Please try again.");
        }
    }

    private static async Task SetBankDetailsWriteBypassAsync(
        SqlConnection connection,
        SqlTransaction tx,
        bool enabled,
        CancellationToken cancellationToken)
    {
        var sql = enabled
            ? @"DECLARE @Bypass varbinary(128) = CONVERT(varbinary(128), CONVERT(nvarchar(64), N'ALLOW_BANKDETAILS_WRITE'));
SET CONTEXT_INFO @Bypass;"
            : "SET CONTEXT_INFO 0x0;";

        await using var cmd = new SqlCommand(sql, connection, tx);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string FormatSqlError(SqlException ex)
    {
        if (ex.Message.Contains("BankDetails is read-only", StringComparison.OrdinalIgnoreCase))
        {
            return "Bank statement data is protected and could not be updated. Verification was not saved.";
        }

        if (ex.Number is 547)
        {
            return "Save failed because of a related data rule. Check the entered values and try again.";
        }

        if (ex.Number is 2627 or 2601)
        {
            return "Save failed because a duplicate value was detected.";
        }

        var firstLine = ex.Message
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()
            ?.Trim();

        return string.IsNullOrWhiteSpace(firstLine)
            ? "Database error while saving verification. Please try again."
            : firstLine;
    }

    private static void AddVerificationParameters(
        SqlCommand cmd,
        BankDetailsFormModel model,
        string status,
        string level,
        string dataSource,
        int? verifiedByUserId,
        bool isVerified)
    {
        cmd.Parameters.Add(new SqlParameter("@BankDetailsId", model.BankDetailsId));
        cmd.Parameters.Add(new SqlParameter("@VerificationLevel", level));
        cmd.Parameters.Add(new SqlParameter("@AllocationAccRefNo", DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@AllocationInstallmentNo", (object?)model.AllocationInstallmentNo ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@Status", status));
        cmd.Parameters.Add(new SqlParameter("@DataSource", dataSource));
        cmd.Parameters.Add(new SqlParameter("@EntryType", (object?)model.EntryType ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@AccountHead", (object?)model.AccountHead ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@VerifiedBy", isVerified ? (object?)verifiedByUserId ?? DBNull.Value : DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@VerifiedAt", isVerified ? DateTime.UtcNow : DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@Notes", (object?)model.VerificationNotes ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@ExtractedRefs", DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@CaseId", DBNull.Value));
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using (var clearVerifications = new SqlCommand(
            "UPDATE dbo.BankDVerification SET BankDetailsId = NULL WHERE BankDetailsId = @Id;", connection))
        {
            clearVerifications.Parameters.Add(new SqlParameter("@Id", id));
            await clearVerifications.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var cmd = new SqlCommand("DELETE FROM dbo.BankDetails WHERE BankDetailsId = @Id;", connection);
        cmd.Parameters.Add(new SqlParameter("@Id", id));
        return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<ExcelImportResult> ImportExcelRowsAsync(
        IReadOnlyList<ExcelImportRow> rows,
        string fileName,
        string sheetName,
        int? importedBy,
        string? importedByName,
        CancellationToken cancellationToken = default)
    {
        var result = new ExcelImportResult
        {
            FileName = fileName,
            SheetName = sheetName
        };

        if (rows.Count == 0)
        {
            result.Error = "No data rows found to import.";
            return result;
        }

        var projects = await GetProjectsAsync(cancellationToken);
        var banks = await GetBanksDetailedAsync(cancellationToken);

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await SetBankDetailsWriteBypassAsync(connection, tx, enabled: true, cancellationToken);

            const string batchSql = @"
INSERT INTO dbo.ImportBatches (
    SourceType, SourceSystem, FileName, SheetName, BankId, ProjectId, ImportedBy, RowCnt, Notes
)
OUTPUT INSERTED.ImportBatchId
VALUES (
    N'Excel', N'Legacy', @FileName, @SheetName, NULL, NULL, @ImportedBy, 0, @Notes
);";

            int batchId;
            await using (var batchCmd = new SqlCommand(batchSql, connection, tx))
            {
                batchCmd.Parameters.Add(new SqlParameter("@FileName", Truncate(fileName, 260) ?? "upload.xlsx"));
                batchCmd.Parameters.Add(new SqlParameter("@SheetName", Truncate(sheetName, 100) ?? (object)DBNull.Value));
                batchCmd.Parameters.Add(new SqlParameter("@ImportedBy", (object?)importedBy ?? DBNull.Value));
                batchCmd.Parameters.Add(new SqlParameter("@Notes", $"Excel import of {rows.Count} parsed row(s)."));
                batchId = Convert.ToInt32(await batchCmd.ExecuteScalarAsync(cancellationToken));
            }

            const string insertSql = @"
INSERT INTO dbo.BankDetails (
    ProjectId, ReceiptDate, BankId, AccountNo, BankRegNo, BankProjectName, BankAppName, BankAppNo,
    AccountRefNo, DSNo, ChallanNo, InstrumentNo, Debit, Credit, Description, Remarks,
    SourceType, SourceSystem, ImportBatchId, CreatedBy, AddMethod
)
VALUES (
    @ProjectId, @ReceiptDate, @BankId, @AccountNo, @BankRegNo, @BankProjectName, @BankAppName, @BankAppNo,
    @AccountRefNo, @DSNo, @ChallanNo, @InstrumentNo, @Debit, @Credit, @Description, @Remarks,
    N'Excel', N'Legacy', @ImportBatchId, @CreatedBy, @AddMethod
);";

            var imported = 0;
            var skipped = 0;
            var warnings = new List<string>();
            var who = string.IsNullOrWhiteSpace(importedByName) ? "Unknown" : importedByName.Trim();
            var addMethod = Truncate($"Import By {who}, {DateTime.Now:dd-MMM-yyyy}", 200)!;

            foreach (var row in rows)
            {
                try
                {
                    var projectId = ResolveProjectId(row.ProjectName, projects);
                    if (projectId is null)
                    {
                        skipped++;
                        if (warnings.Count < 20)
                        {
                            warnings.Add($"Row skipped: Project '{row.ProjectName ?? "(empty)"}' not found in Projects.");
                        }

                        continue;
                    }

                    var bankId = ResolveBankId(row.BankName, banks);

                    await using var insertCmd = new SqlCommand(insertSql, connection, tx);
                    insertCmd.Parameters.Add(new SqlParameter("@ProjectId", projectId));
                    insertCmd.Parameters.Add(new SqlParameter("@ReceiptDate", (object?)row.ReceiptDate ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@BankId", (object?)bankId ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@AccountNo", (object?)Truncate(row.AccountNo, 50) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@BankRegNo", (object?)Truncate(row.RegNo, 50) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@BankProjectName", (object?)Truncate(row.ProjectName, 200) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@BankAppName", (object?)Truncate(row.CustomerName, 200) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@BankAppNo", (object?)Truncate(row.ApplicationNo, 100) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@AccountRefNo", (object?)Truncate(row.TxnRef, 50) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@DSNo", (object?)Truncate(row.BranchCode, 50) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@ChallanNo", (object?)Truncate(row.ChallanNo, 50) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@InstrumentNo",
                        string.IsNullOrWhiteSpace(row.InstrumentNo) ? "0" : Truncate(row.InstrumentNo, 50)!));
                    insertCmd.Parameters.Add(new SqlParameter("@Debit", row.Debit));
                    insertCmd.Parameters.Add(new SqlParameter("@Credit", row.Credit));
                    insertCmd.Parameters.Add(new SqlParameter("@Description", (object?)row.Description ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@Remarks", (object?)Truncate(row.BranchName, 500) ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@ImportBatchId", batchId));
                    insertCmd.Parameters.Add(new SqlParameter("@CreatedBy", (object?)importedBy ?? DBNull.Value));
                    insertCmd.Parameters.Add(new SqlParameter("@AddMethod", addMethod));
                    await insertCmd.ExecuteNonQueryAsync(cancellationToken);
                    imported++;
                }
                catch (Exception ex)
                {
                    skipped++;
                    if (warnings.Count < 20)
                    {
                        warnings.Add($"Row skipped: {ex.Message}");
                    }
                }
            }

            await using (var updateBatch = new SqlCommand(
                "UPDATE dbo.ImportBatches SET RowCnt = @RowCnt WHERE ImportBatchId = @ImportBatchId;", connection, tx))
            {
                updateBatch.Parameters.Add(new SqlParameter("@RowCnt", imported));
                updateBatch.Parameters.Add(new SqlParameter("@ImportBatchId", batchId));
                await updateBatch.ExecuteNonQueryAsync(cancellationToken);
            }

            await SetBankDetailsWriteBypassAsync(connection, tx, enabled: false, cancellationToken);
            await tx.CommitAsync(cancellationToken);

            result.Success = imported > 0;
            result.ImportBatchId = batchId;
            result.ImportedCount = imported;
            result.SkippedCount = skipped;
            result.Warnings = warnings;
            if (imported == 0)
            {
                result.Error = "No rows were imported.";
            }

            return result;
        }
        catch (SqlException ex)
        {
            try { await SetBankDetailsWriteBypassAsync(connection, tx, enabled: false, cancellationToken); } catch { /* ignore */ }
            try { await tx.RollbackAsync(cancellationToken); } catch { /* ignore */ }
            result.Error = FormatSqlError(ex);
            return result;
        }
        catch (Exception ex)
        {
            try { await tx.RollbackAsync(cancellationToken); } catch { /* ignore */ }
            result.Error = $"Import failed: {ex.Message}";
            return result;
        }
    }

    public async Task<IReadOnlyList<LookupItem>> GetProjectsAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT ProjectId, ProjectName FROM dbo.Projects WHERE IsActive = 1 ORDER BY ProjectName;";
        return await GetLookupsAsync(sql, "ProjectId", "ProjectName", cancellationToken);
    }

    /// <summary>
    /// Returns projects in Configurations order. Creates missing dbo.Projects rows so ProjectId FKs stay valid.
    /// </summary>
    public async Task<IReadOnlyList<LookupItem>> GetProjectsFromConfigNamesAsync(
        IReadOnlyList<string> configProjectNames,
        CancellationToken cancellationToken = default)
    {
        if (configProjectNames.Count == 0)
        {
            return Array.Empty<LookupItem>();
        }

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var existing = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        await using (var listCmd = new SqlCommand(
            "SELECT ProjectId, ProjectName FROM dbo.Projects;", connection))
        await using (var reader = await listCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                existing[reader.GetString(1)] = reader.GetInt32(0);
            }
        }

        var result = new List<LookupItem>();
        foreach (var rawName in configProjectNames)
        {
            var name = rawName.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (!existing.TryGetValue(name, out var projectId))
            {
                var code = name.Length <= 20 ? name : name[..20];
                const string insertSql = @"
INSERT INTO dbo.Projects (ProjectCode, ProjectName, IsActive)
OUTPUT INSERTED.ProjectId
VALUES (@ProjectCode, @ProjectName, 1);";

                await using var insertCmd = new SqlCommand(insertSql, connection);
                insertCmd.Parameters.Add(new SqlParameter("@ProjectCode", code));
                insertCmd.Parameters.Add(new SqlParameter("@ProjectName", name));
                projectId = Convert.ToInt32(await insertCmd.ExecuteScalarAsync(cancellationToken));
                existing[name] = projectId;
            }

            result.Add(new LookupItem { Id = projectId, Name = name });
        }

        return result;
    }

    public async Task<IReadOnlyList<LookupItem>> GetBanksAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT BankId, BankName FROM dbo.Banks WHERE IsActive = 1 ORDER BY BankName;";
        return await GetLookupsAsync(sql, "BankId", "BankName", cancellationToken);
    }

    /// <summary>
    /// Returns banks in Configurations order. Creates missing dbo.Banks rows so BankId FKs stay valid.
    /// </summary>
    public async Task<IReadOnlyList<LookupItem>> GetBanksFromConfigNamesAsync(
        IReadOnlyList<string> configBankNames,
        CancellationToken cancellationToken = default)
    {
        if (configBankNames.Count == 0)
        {
            return Array.Empty<LookupItem>();
        }

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var existing = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        await using (var listCmd = new SqlCommand(
            "SELECT BankId, BankName FROM dbo.Banks;", connection))
        await using (var reader = await listCmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                existing[reader.GetString(1)] = reader.GetInt32(0);
            }
        }

        var result = new List<LookupItem>();
        foreach (var rawName in configBankNames)
        {
            var name = rawName.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (!existing.TryGetValue(name, out var bankId))
            {
                var code = name.Length <= 20 ? name : name[..20];
                const string insertSql = @"
INSERT INTO dbo.Banks (BankCode, BankName, IsActive)
OUTPUT INSERTED.BankId
VALUES (@BankCode, @BankName, 1);";

                await using var insertCmd = new SqlCommand(insertSql, connection);
                insertCmd.Parameters.Add(new SqlParameter("@BankCode", code));
                insertCmd.Parameters.Add(new SqlParameter("@BankName", name));
                bankId = Convert.ToInt32(await insertCmd.ExecuteScalarAsync(cancellationToken));
                existing[name] = bankId;
            }

            result.Add(new LookupItem { Id = bankId, Name = name });
        }

        return result;
    }

    private async Task<IReadOnlyList<(int Id, string Code, string Name)>> GetBanksDetailedAsync(CancellationToken cancellationToken)
    {
        const string sql = "SELECT BankId, BankCode, BankName FROM dbo.Banks WHERE IsActive = 1 ORDER BY BankName;";
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        var items = new List<(int, string, string)>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add((
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2)));
        }

        return items;
    }

    private static int? ResolveProjectId(string? excelProject, IReadOnlyList<LookupItem> projects)
    {
        if (string.IsNullOrWhiteSpace(excelProject) || projects.Count == 0)
        {
            return null;
        }

        var match = projects.FirstOrDefault(p =>
            excelProject.Contains(p.Name, StringComparison.OrdinalIgnoreCase)
            || p.Name.Contains(excelProject.Trim(), StringComparison.OrdinalIgnoreCase));
        return match?.Id;
    }

    private static int? ResolveBankId(
        string? excelBank,
        IReadOnlyList<(int Id, string Code, string Name)> banks)
    {
        if (string.IsNullOrWhiteSpace(excelBank) || banks.Count == 0)
        {
            return null;
        }

        var match = banks.FirstOrDefault(b =>
            excelBank.Contains(b.Code, StringComparison.OrdinalIgnoreCase)
            || excelBank.Contains(b.Name, StringComparison.OrdinalIgnoreCase));
        return match.Id > 0 ? match.Id : null;
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        value = value.Trim();
        return value.Length <= max ? value : value[..max];
    }

    private async Task<IReadOnlyList<LookupItem>> GetLookupsAsync(
        string sql,
        string idColumn,
        string nameColumn,
        CancellationToken cancellationToken)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        var items = new List<LookupItem>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new LookupItem
            {
                Id = reader.GetInt32(reader.GetOrdinal(idColumn)),
                Name = reader.GetString(reader.GetOrdinal(nameColumn))
            });
        }

        return items;
    }

    private static void AddWriteParameters(SqlCommand cmd, BankDetailsFormModel model)
    {
        cmd.Parameters.Add(new SqlParameter("@ProjectId", model.ProjectId));
        cmd.Parameters.Add(new SqlParameter("@ReceiptDate", (object?)model.ReceiptDate ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@BankId", (object?)model.BankId ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@AccountNo", (object?)model.AccountNo ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@BankRegNo", (object?)model.BankRegNo ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@BankProjectName", (object?)model.BankProjectName ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@BankAppName", (object?)model.BankAppName ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@BankAppNo", (object?)model.BankAppNo ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@AccountRefNo", (object?)model.AccountRefNo ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@DSNo", (object?)model.DSNo ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@ChallanNo", (object?)model.ChallanNo ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@InstrumentNo", string.IsNullOrWhiteSpace(model.InstrumentNo) ? "0" : model.InstrumentNo));
        cmd.Parameters.Add(new SqlParameter("@Debit", model.Debit));
        cmd.Parameters.Add(new SqlParameter("@Credit", model.Credit));
        cmd.Parameters.Add(new SqlParameter("@Description", (object?)model.Description ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@Remarks", (object?)model.Remarks ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@SourceType", model.SourceType));
        cmd.Parameters.Add(new SqlParameter("@SourceSystem", string.IsNullOrWhiteSpace(model.SourceSystem) ? "Direct" : model.SourceSystem));
    }

    private static BankDetailsListItem MapListItem(SqlDataReader reader)
    {
        return new BankDetailsListItem
        {
            BankDetailsId = reader.GetInt32(reader.GetOrdinal("BankDetailsId")),
            ReceiptDate = reader.IsDBNull(reader.GetOrdinal("ReceiptDate")) ? null : reader.GetDateTime(reader.GetOrdinal("ReceiptDate")),
            ProjectName = reader.IsDBNull(reader.GetOrdinal("ProjectName")) ? null : reader.GetString(reader.GetOrdinal("ProjectName")),
            BankName = reader.IsDBNull(reader.GetOrdinal("BankName")) ? null : reader.GetString(reader.GetOrdinal("BankName")),
            AccountNo = reader.IsDBNull(reader.GetOrdinal("AccountNo")) ? null : reader.GetString(reader.GetOrdinal("AccountNo")),
            AccountRefNo = reader.IsDBNull(reader.GetOrdinal("AccountRefNo")) ? null : reader.GetString(reader.GetOrdinal("AccountRefNo")),
            BankRegNo = reader.IsDBNull(reader.GetOrdinal("BankRegNo")) ? null : reader.GetString(reader.GetOrdinal("BankRegNo")),
            BankAppName = reader.IsDBNull(reader.GetOrdinal("BankAppName")) ? null : reader.GetString(reader.GetOrdinal("BankAppName")),
            ChallanNo = reader.IsDBNull(reader.GetOrdinal("ChallanNo")) ? null : reader.GetString(reader.GetOrdinal("ChallanNo")),
            InstrumentNo = reader.GetString(reader.GetOrdinal("InstrumentNo")),
            Debit = reader.GetDecimal(reader.GetOrdinal("Debit")),
            Credit = reader.GetDecimal(reader.GetOrdinal("Credit")),
            SourceType = reader.GetString(reader.GetOrdinal("SourceType")),
            VerificationStatus = reader.IsDBNull(reader.GetOrdinal("VerificationStatus")) ? "Unverified" : reader.GetString(reader.GetOrdinal("VerificationStatus"))
        };
    }

    private static BankDetailsFormModel MapForm(SqlDataReader reader)
    {
        return new BankDetailsFormModel
        {
            BankDetailsId = reader.GetInt32(reader.GetOrdinal("BankDetailsId")),
            ProjectId = reader.GetInt32(reader.GetOrdinal("ProjectId")),
            ReceiptDate = reader.IsDBNull(reader.GetOrdinal("ReceiptDate")) ? null : reader.GetDateTime(reader.GetOrdinal("ReceiptDate")),
            BankId = reader.IsDBNull(reader.GetOrdinal("BankId")) ? null : reader.GetInt32(reader.GetOrdinal("BankId")),
            AccountNo = reader.IsDBNull(reader.GetOrdinal("AccountNo")) ? null : reader.GetString(reader.GetOrdinal("AccountNo")),
            BankRegNo = reader.IsDBNull(reader.GetOrdinal("BankRegNo")) ? null : reader.GetString(reader.GetOrdinal("BankRegNo")),
            BankProjectName = reader.IsDBNull(reader.GetOrdinal("BankProjectName")) ? null : reader.GetString(reader.GetOrdinal("BankProjectName")),
            BankAppName = reader.IsDBNull(reader.GetOrdinal("BankAppName")) ? null : reader.GetString(reader.GetOrdinal("BankAppName")),
            BankAppNo = reader.IsDBNull(reader.GetOrdinal("BankAppNo")) ? null : reader.GetString(reader.GetOrdinal("BankAppNo")),
            AccountRefNo = reader.IsDBNull(reader.GetOrdinal("AccountRefNo")) ? null : reader.GetString(reader.GetOrdinal("AccountRefNo")),
            DSNo = reader.IsDBNull(reader.GetOrdinal("DSNo")) ? null : reader.GetString(reader.GetOrdinal("DSNo")),
            ChallanNo = reader.IsDBNull(reader.GetOrdinal("ChallanNo")) ? null : reader.GetString(reader.GetOrdinal("ChallanNo")),
            InstrumentNo = reader.GetString(reader.GetOrdinal("InstrumentNo")),
            Debit = reader.GetDecimal(reader.GetOrdinal("Debit")),
            Credit = reader.GetDecimal(reader.GetOrdinal("Credit")),
            Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? null : reader.GetString(reader.GetOrdinal("Description")),
            Remarks = reader.IsDBNull(reader.GetOrdinal("Remarks")) ? null : reader.GetString(reader.GetOrdinal("Remarks")),
            SourceType = reader.GetString(reader.GetOrdinal("SourceType")),
            SourceSystem = reader.GetString(reader.GetOrdinal("SourceSystem")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            UpdatedAt = reader.IsDBNull(reader.GetOrdinal("UpdatedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("UpdatedAt")),
            ProjectName = reader.IsDBNull(reader.GetOrdinal("ProjectName")) ? null : reader.GetString(reader.GetOrdinal("ProjectName")),
            BankName = reader.IsDBNull(reader.GetOrdinal("BankName")) ? null : reader.GetString(reader.GetOrdinal("BankName")),
            VerificationStatus = reader.IsDBNull(reader.GetOrdinal("VerificationStatus")) ? "Unverified" : reader.GetString(reader.GetOrdinal("VerificationStatus")),
            CreatedBy = reader.IsDBNull(reader.GetOrdinal("CreatedBy")) ? null : reader.GetInt32(reader.GetOrdinal("CreatedBy")),
            CreatedByName = reader.IsDBNull(reader.GetOrdinal("CreatedByName")) ? null : reader.GetString(reader.GetOrdinal("CreatedByName")),
            AddMethod = reader.IsDBNull(reader.GetOrdinal("AddMethod")) ? null : reader.GetString(reader.GetOrdinal("AddMethod")),
            BankDVerificationId = reader.IsDBNull(reader.GetOrdinal("BankDVerificationId")) ? null : reader.GetInt32(reader.GetOrdinal("BankDVerificationId")),
            VerificationLevel = reader.IsDBNull(reader.GetOrdinal("VerificationLevel")) ? null : reader.GetString(reader.GetOrdinal("VerificationLevel")),
            AllocationAccRefNo = reader.IsDBNull(reader.GetOrdinal("AllocationAccRefNo")) ? null : reader.GetString(reader.GetOrdinal("AllocationAccRefNo")),
            AllocationInstallmentNo = reader.IsDBNull(reader.GetOrdinal("AllocationInstallmentNo")) ? null : reader.GetString(reader.GetOrdinal("AllocationInstallmentNo")),
            VerificationDataSource = reader.IsDBNull(reader.GetOrdinal("VerificationDataSource")) ? null : reader.GetString(reader.GetOrdinal("VerificationDataSource")),
            EntryType = reader.IsDBNull(reader.GetOrdinal("EntryType")) ? null : reader.GetString(reader.GetOrdinal("EntryType")),
            AccountHead = reader.IsDBNull(reader.GetOrdinal("AccountHead")) ? null : reader.GetString(reader.GetOrdinal("AccountHead")),
            VerifiedBy = reader.IsDBNull(reader.GetOrdinal("VerifiedBy")) ? null : reader.GetInt32(reader.GetOrdinal("VerifiedBy")),
            VerifiedByName = reader.IsDBNull(reader.GetOrdinal("VerifiedByName")) ? null : reader.GetString(reader.GetOrdinal("VerifiedByName")),
            VerifiedAt = reader.IsDBNull(reader.GetOrdinal("VerifiedAt")) ? null : reader.GetDateTime(reader.GetOrdinal("VerifiedAt")),
            VerificationNotes = reader.IsDBNull(reader.GetOrdinal("VerificationNotes")) ? null : reader.GetString(reader.GetOrdinal("VerificationNotes")),
            ExtractedRefs = reader.IsDBNull(reader.GetOrdinal("ExtractedRefs")) ? null : reader.GetString(reader.GetOrdinal("ExtractedRefs")),
            CaseId = reader.IsDBNull(reader.GetOrdinal("CaseId")) ? null : reader.GetInt32(reader.GetOrdinal("CaseId"))
        };
    }

    private static SqlParameter CloneParameter(SqlParameter source)
    {
        return new SqlParameter(source.ParameterName, source.Value ?? DBNull.Value);
    }
}
