using System.Text.Json;
using Microsoft.Data.SqlClient;
using Recipts_Verification.Models;

namespace Recipts_Verification.Data;

public class AuditLogRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    private readonly SqlConnectionFactory _connectionFactory;

    public AuditLogRepository(SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<AuditLogItem>> GetByRecordAsync(
        string tableName,
        string recordId,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT
    AuditLogId,
    EventTime,
    UserId,
    UserName,
    EventType,
    TableName,
    RecordId,
    Description,
    OldValues,
    NewValues
FROM dbo.AuditLog
WHERE TableName = @TableName
  AND RecordId = @RecordId
ORDER BY EventTime DESC, AuditLogId DESC;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@TableName", tableName));
        cmd.Parameters.Add(new SqlParameter("@RecordId", recordId));

        var items = new List<AuditLogItem>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(Map(reader));
        }

        return items;
    }

    public async Task InsertAsync(
        string eventType,
        string tableName,
        string recordId,
        string description,
        IReadOnlyDictionary<string, string?>? oldValues,
        IReadOnlyDictionary<string, string?>? newValues,
        int? userId,
        string? userName,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO dbo.AuditLog (
    EventTime, UserId, UserName, EventType, TableName, RecordId, Description, OldValues, NewValues
)
VALUES (
    SYSDATETIME(), @UserId, @UserName, @EventType, @TableName, @RecordId, @Description, @OldValues, @NewValues
);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserId", (object?)userId ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@UserName", (object?)userName ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@EventType", eventType));
        cmd.Parameters.Add(new SqlParameter("@TableName", tableName));
        cmd.Parameters.Add(new SqlParameter("@RecordId", recordId));
        cmd.Parameters.Add(new SqlParameter("@Description",
            description.Length > 500 ? description[..500] : description));
        cmd.Parameters.Add(new SqlParameter("@OldValues",
            oldValues is { Count: > 0 } ? JsonSerializer.Serialize(oldValues, JsonOptions) : DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@NewValues",
            newValues is { Count: > 0 } ? JsonSerializer.Serialize(newValues, JsonOptions) : DBNull.Value));
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public static IReadOnlyList<FieldChange> ParseFieldChanges(string? oldValuesJson, string? newValuesJson)
    {
        var oldDict = Deserialize(oldValuesJson);
        var newDict = Deserialize(newValuesJson);
        var keys = oldDict.Keys.Union(newDict.Keys, StringComparer.OrdinalIgnoreCase)
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return keys.Select(key => new FieldChange
        {
            Field = key,
            OldValue = oldDict.TryGetValue(key, out var oldVal) ? oldVal : null,
            NewValue = newDict.TryGetValue(key, out var newVal) ? newVal : null
        }).ToList();
    }

    public static (Dictionary<string, string?> OldValues, Dictionary<string, string?> NewValues, List<string> ChangedFields)
        DiffVerification(BankDetailsFormModel before, BankDetailsFormModel after)
    {
        var pairs = new (string Field, string? Before, string? After)[]
        {
            ("Status", Norm(before.VerificationStatus), Norm(after.VerificationStatus)),
            ("Verification Source", Norm(before.VerificationDataSource), Norm(after.VerificationDataSource)),
            ("Entry Type", Norm(before.EntryType), Norm(after.EntryType)),
            ("Account Head", Norm(before.AccountHead), Norm(after.AccountHead)),
            ("Installment No", Norm(before.AllocationInstallmentNo), Norm(after.AllocationInstallmentNo)),
            ("Comments", Norm(before.VerificationNotes), Norm(after.VerificationNotes)),
            ("DS No", Norm(before.DSNo), Norm(after.DSNo)),
            ("Instrument No", Norm(before.InstrumentNo), Norm(after.InstrumentNo)),
            ("Project Id", before.ProjectId.ToString(), after.ProjectId.ToString()),
            ("Applicant Name", Norm(before.BankAppName), Norm(after.BankAppName)),
            ("Reg No", Norm(before.BankRegNo), Norm(after.BankRegNo)),
            ("App No", Norm(before.BankAppNo), Norm(after.BankAppNo))
        };

        var oldValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var newValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var changed = new List<string>();

        foreach (var (field, oldVal, newVal) in pairs)
        {
            if (string.Equals(oldVal ?? string.Empty, newVal ?? string.Empty, StringComparison.Ordinal))
            {
                continue;
            }

            oldValues[field] = oldVal;
            newValues[field] = newVal;
            changed.Add(field);
        }

        return (oldValues, newValues, changed);
    }

    private static Dictionary<string, string?> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string?>>(json)
                   ?? new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string? Norm(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AuditLogItem Map(SqlDataReader reader)
    {
        var oldValues = reader.IsDBNull(reader.GetOrdinal("OldValues"))
            ? null
            : reader.GetString(reader.GetOrdinal("OldValues"));
        var newValues = reader.IsDBNull(reader.GetOrdinal("NewValues"))
            ? null
            : reader.GetString(reader.GetOrdinal("NewValues"));

        return new AuditLogItem
        {
            AuditLogId = reader.GetInt64(reader.GetOrdinal("AuditLogId")),
            EventTime = reader.GetDateTime(reader.GetOrdinal("EventTime")),
            UserId = reader.IsDBNull(reader.GetOrdinal("UserId"))
                ? null
                : reader.GetInt32(reader.GetOrdinal("UserId")),
            UserName = reader.IsDBNull(reader.GetOrdinal("UserName"))
                ? null
                : reader.GetString(reader.GetOrdinal("UserName")),
            EventType = reader.GetString(reader.GetOrdinal("EventType")),
            TableName = reader.IsDBNull(reader.GetOrdinal("TableName"))
                ? null
                : reader.GetString(reader.GetOrdinal("TableName")),
            RecordId = reader.IsDBNull(reader.GetOrdinal("RecordId"))
                ? null
                : reader.GetString(reader.GetOrdinal("RecordId")),
            Description = reader.IsDBNull(reader.GetOrdinal("Description"))
                ? null
                : reader.GetString(reader.GetOrdinal("Description")),
            OldValues = oldValues,
            NewValues = newValues,
            FieldChanges = ParseFieldChanges(oldValues, newValues)
        };
    }
}
