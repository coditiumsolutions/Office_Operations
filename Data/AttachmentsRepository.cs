using Microsoft.Data.SqlClient;
using Recipts_Verification.Models;

namespace Recipts_Verification.Data;

public class AttachmentsRepository
{
    private readonly SqlConnectionFactory _connectionFactory;

    public AttachmentsRepository(SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<BankDetailsAttachment>> GetByBankDetailsIdAsync(
        int bankDetailsId,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT
    a.AttachmentId,
    a.BankDetailsId,
    a.SlotNumber,
    a.OriginalFileName,
    a.StoredFileName,
    a.ContentType,
    a.FileSizeBytes,
    a.UploadedBy,
    u.UserName AS UploadedByName,
    a.UploadedAt
FROM dbo.BankDetailsAttachments a
LEFT JOIN dbo.Users u ON u.UserId = a.UploadedBy
WHERE a.BankDetailsId = @BankDetailsId
ORDER BY a.SlotNumber;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@BankDetailsId", bankDetailsId));

        var items = new List<BankDetailsAttachment>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(Map(reader));
        }

        return items;
    }

    public async Task<BankDetailsAttachment?> GetByIdAsync(
        int attachmentId,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT
    a.AttachmentId,
    a.BankDetailsId,
    a.SlotNumber,
    a.OriginalFileName,
    a.StoredFileName,
    a.ContentType,
    a.FileSizeBytes,
    a.UploadedBy,
    u.UserName AS UploadedByName,
    a.UploadedAt
FROM dbo.BankDetailsAttachments a
LEFT JOIN dbo.Users u ON u.UserId = a.UploadedBy
WHERE a.AttachmentId = @AttachmentId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@AttachmentId", attachmentId));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return Map(reader);
    }

    public async Task<BankDetailsAttachment?> GetBySlotAsync(
        int bankDetailsId,
        byte slotNumber,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT
    a.AttachmentId,
    a.BankDetailsId,
    a.SlotNumber,
    a.OriginalFileName,
    a.StoredFileName,
    a.ContentType,
    a.FileSizeBytes,
    a.UploadedBy,
    u.UserName AS UploadedByName,
    a.UploadedAt
FROM dbo.BankDetailsAttachments a
LEFT JOIN dbo.Users u ON u.UserId = a.UploadedBy
WHERE a.BankDetailsId = @BankDetailsId
  AND a.SlotNumber = @SlotNumber;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@BankDetailsId", bankDetailsId));
        cmd.Parameters.Add(new SqlParameter("@SlotNumber", slotNumber));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return Map(reader);
    }

    public async Task<int> UpsertAsync(
        BankDetailsAttachment attachment,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
MERGE dbo.BankDetailsAttachments AS target
USING (SELECT @BankDetailsId AS BankDetailsId, @SlotNumber AS SlotNumber) AS source
ON target.BankDetailsId = source.BankDetailsId AND target.SlotNumber = source.SlotNumber
WHEN MATCHED THEN
    UPDATE SET
        OriginalFileName = @OriginalFileName,
        StoredFileName = @StoredFileName,
        ContentType = @ContentType,
        FileSizeBytes = @FileSizeBytes,
        UploadedBy = @UploadedBy,
        UploadedAt = SYSDATETIME()
WHEN NOT MATCHED THEN
    INSERT (BankDetailsId, SlotNumber, OriginalFileName, StoredFileName, ContentType, FileSizeBytes, UploadedBy, UploadedAt)
    VALUES (@BankDetailsId, @SlotNumber, @OriginalFileName, @StoredFileName, @ContentType, @FileSizeBytes, @UploadedBy, SYSDATETIME())
OUTPUT INSERTED.AttachmentId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@BankDetailsId", attachment.BankDetailsId));
        cmd.Parameters.Add(new SqlParameter("@SlotNumber", attachment.SlotNumber));
        cmd.Parameters.Add(new SqlParameter("@OriginalFileName", attachment.OriginalFileName));
        cmd.Parameters.Add(new SqlParameter("@StoredFileName", attachment.StoredFileName));
        cmd.Parameters.Add(new SqlParameter("@ContentType", (object?)attachment.ContentType ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@FileSizeBytes", attachment.FileSizeBytes));
        cmd.Parameters.Add(new SqlParameter("@UploadedBy", (object?)attachment.UploadedBy ?? DBNull.Value));

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    public async Task<bool> DeleteAsync(int attachmentId, CancellationToken cancellationToken = default)
    {
        const string sql = @"DELETE FROM dbo.BankDetailsAttachments WHERE AttachmentId = @AttachmentId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@AttachmentId", attachmentId));
        return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static BankDetailsAttachment Map(SqlDataReader reader)
    {
        return new BankDetailsAttachment
        {
            AttachmentId = reader.GetInt32(reader.GetOrdinal("AttachmentId")),
            BankDetailsId = reader.GetInt32(reader.GetOrdinal("BankDetailsId")),
            SlotNumber = reader.GetByte(reader.GetOrdinal("SlotNumber")),
            OriginalFileName = reader.GetString(reader.GetOrdinal("OriginalFileName")),
            StoredFileName = reader.GetString(reader.GetOrdinal("StoredFileName")),
            ContentType = reader.IsDBNull(reader.GetOrdinal("ContentType"))
                ? null
                : reader.GetString(reader.GetOrdinal("ContentType")),
            FileSizeBytes = reader.GetInt64(reader.GetOrdinal("FileSizeBytes")),
            UploadedBy = reader.IsDBNull(reader.GetOrdinal("UploadedBy"))
                ? null
                : reader.GetInt32(reader.GetOrdinal("UploadedBy")),
            UploadedByName = reader.IsDBNull(reader.GetOrdinal("UploadedByName"))
                ? null
                : reader.GetString(reader.GetOrdinal("UploadedByName")),
            UploadedAt = reader.GetDateTime(reader.GetOrdinal("UploadedAt"))
        };
    }
}
