namespace Recipts_Verification.Models;

public class AuditLogItem
{
    public long AuditLogId { get; set; }
    public DateTime EventTime { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? TableName { get; set; }
    public string? RecordId { get; set; }
    public string? Description { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }

    public IReadOnlyList<FieldChange> FieldChanges { get; set; } = Array.Empty<FieldChange>();
}

public class FieldChange
{
    public string Field { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
}
