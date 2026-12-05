using Microsoft.Data.SqlClient;
using Recipts_Verification.Models;

namespace Recipts_Verification.Data;

public class ConfigurationsRepository
{
    private readonly SqlConnectionFactory _connectionFactory;

    public ConfigurationsRepository(SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<ConfigListItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT Id, ConfigKey, ConfigValue, IsActive
FROM dbo.Configurations
ORDER BY ConfigKey;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);

        var items = new List<ConfigListItem>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(MapListItem(reader));
        }

        return items;
    }

    /// <summary>
    /// Reads ConfigValue for a key and splits comma-separated options (e.g. Banks, VerificationSource).
    /// </summary>
    public async Task<IReadOnlyList<string>> GetListValuesByKeyAsync(
        string configKey,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT TOP 1 ConfigValue
FROM dbo.Configurations
WHERE ConfigKey = @ConfigKey
  AND IsActive = 1
ORDER BY Id;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@ConfigKey", configKey.Trim()));

        var raw = await cmd.ExecuteScalarAsync(cancellationToken) as string;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Array.Empty<string>();
        }

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<ConfigFormModel?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT Id, ConfigKey, ConfigValue, IsActive
FROM dbo.Configurations
WHERE Id = @Id;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@Id", id));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ConfigFormModel
        {
            Id = reader.GetInt32(reader.GetOrdinal("Id")),
            ConfigKey = reader.GetString(reader.GetOrdinal("ConfigKey")),
            ConfigValue = reader.GetString(reader.GetOrdinal("ConfigValue")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
        };
    }

    public async Task<bool> ConfigKeyExistsAsync(string configKey, int? excludeId = null, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT COUNT(1)
FROM dbo.Configurations
WHERE ConfigKey = @ConfigKey
  AND (@ExcludeId IS NULL OR Id <> @ExcludeId);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@ConfigKey", configKey.Trim()));
        cmd.Parameters.Add(new SqlParameter("@ExcludeId", (object?)excludeId ?? DBNull.Value));
        var count = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
        return count > 0;
    }

    public async Task<int> CreateAsync(ConfigFormModel model, CancellationToken cancellationToken = default)
    {
        const string sql = @"
INSERT INTO dbo.Configurations (ConfigKey, ConfigValue, IsActive)
OUTPUT INSERTED.Id
VALUES (@ConfigKey, @ConfigValue, @IsActive);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@ConfigKey", model.ConfigKey.Trim()));
        cmd.Parameters.Add(new SqlParameter("@ConfigValue", model.ConfigValue.Trim()));
        cmd.Parameters.Add(new SqlParameter("@IsActive", model.IsActive));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<bool> UpdateAsync(ConfigFormModel model, CancellationToken cancellationToken = default)
    {
        const string sql = @"
UPDATE dbo.Configurations
SET ConfigKey = @ConfigKey,
    ConfigValue = @ConfigValue,
    IsActive = @IsActive
WHERE Id = @Id;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@Id", model.Id));
        cmd.Parameters.Add(new SqlParameter("@ConfigKey", model.ConfigKey.Trim()));
        cmd.Parameters.Add(new SqlParameter("@ConfigValue", model.ConfigValue.Trim()));
        cmd.Parameters.Add(new SqlParameter("@IsActive", model.IsActive));
        return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        const string sql = @"DELETE FROM dbo.Configurations WHERE Id = @Id;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@Id", id));
        return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static ConfigListItem MapListItem(SqlDataReader reader)
    {
        return new ConfigListItem
        {
            Id = reader.GetInt32(reader.GetOrdinal("Id")),
            ConfigKey = reader.GetString(reader.GetOrdinal("ConfigKey")),
            ConfigValue = reader.GetString(reader.GetOrdinal("ConfigValue")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
        };
    }
}
