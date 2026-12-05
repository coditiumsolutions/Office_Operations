using Microsoft.Data.SqlClient;
using Recipts_Verification.Models;
using Recipts_Verification.Services;

namespace Recipts_Verification.Data;

public class UsersRepository
{
    private readonly SqlConnectionFactory _connectionFactory;

    public UsersRepository(SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<AppUser?> FindByUserNameAsync(
        string userName,
        string? module = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT UserId, UserName, DisplayName, Role, MustChangePassword, PasswordHash, PasswordSalt, HashAlgorithm, IsActive
FROM dbo.Users
WHERE UserName = @UserName;";

        await using var connection = _connectionFactory.CreateConnection(module);
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserName", userName.Trim()));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return MapAppUser(reader);
    }

    public async Task<IReadOnlyList<UserListItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT UserId, UserName, DisplayName, Role, IsActive, MustChangePassword, LastLoginAt, CreatedAt
FROM dbo.Users
ORDER BY UserName;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);

        var items = new List<UserListItem>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new UserListItem
            {
                UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                UserName = reader.GetString(reader.GetOrdinal("UserName")),
                DisplayName = reader.IsDBNull(reader.GetOrdinal("DisplayName")) ? null : reader.GetString(reader.GetOrdinal("DisplayName")),
                Role = reader.GetString(reader.GetOrdinal("Role")),
                IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
                MustChangePassword = reader.GetBoolean(reader.GetOrdinal("MustChangePassword")),
                LastLoginAt = reader.IsDBNull(reader.GetOrdinal("LastLoginAt")) ? null : reader.GetDateTime(reader.GetOrdinal("LastLoginAt")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
            });
        }

        return items;
    }

    public async Task<UserFormModel?> GetByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT UserId, UserName, DisplayName, Role, IsActive, MustChangePassword, LastLoginAt, CreatedAt
FROM dbo.Users
WHERE UserId = @UserId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserId", userId));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new UserFormModel
        {
            UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
            UserName = reader.GetString(reader.GetOrdinal("UserName")),
            DisplayName = reader.IsDBNull(reader.GetOrdinal("DisplayName")) ? null : reader.GetString(reader.GetOrdinal("DisplayName")),
            Role = reader.GetString(reader.GetOrdinal("Role")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            MustChangePassword = reader.GetBoolean(reader.GetOrdinal("MustChangePassword")),
            LastLoginAt = reader.IsDBNull(reader.GetOrdinal("LastLoginAt")) ? null : reader.GetDateTime(reader.GetOrdinal("LastLoginAt")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
        };
    }

    public async Task<bool> UserNameExistsAsync(string userName, int? excludeUserId = null, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT COUNT(1)
FROM dbo.Users
WHERE UserName = @UserName
  AND (@ExcludeUserId IS NULL OR UserId <> @ExcludeUserId);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserName", userName.Trim()));
        cmd.Parameters.Add(new SqlParameter("@ExcludeUserId", (object?)excludeUserId ?? DBNull.Value));
        var count = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
        return count > 0;
    }

    public async Task<int> CreateAsync(UserFormModel model, string password, int? createdBy, CancellationToken cancellationToken = default)
    {
        var salt = PasswordHasher.CreateSalt();
        var hash = PasswordHasher.Hash(password, salt);

        const string sql = @"
INSERT INTO dbo.Users (
    UserName, PasswordHash, PasswordSalt, HashAlgorithm, Role, DisplayName,
    IsActive, MustChangePassword, CreatedBy
)
OUTPUT INSERTED.UserId
VALUES (
    @UserName, @PasswordHash, @PasswordSalt, N'SHA2_512', @Role, @DisplayName,
    @IsActive, @MustChangePassword, @CreatedBy
);";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserName", model.UserName.Trim()));
        cmd.Parameters.Add(new SqlParameter("@PasswordHash", hash));
        cmd.Parameters.Add(new SqlParameter("@PasswordSalt", salt));
        cmd.Parameters.Add(new SqlParameter("@Role", model.Role));
        cmd.Parameters.Add(new SqlParameter("@DisplayName", (object?)model.DisplayName ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@IsActive", model.IsActive));
        cmd.Parameters.Add(new SqlParameter("@MustChangePassword", model.MustChangePassword));
        cmd.Parameters.Add(new SqlParameter("@CreatedBy", (object?)createdBy ?? DBNull.Value));
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<bool> UpdateAsync(UserFormModel model, string? newPassword, int? updatedBy, CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(newPassword))
        {
            var salt = PasswordHasher.CreateSalt();
            var hash = PasswordHasher.Hash(newPassword, salt);
            const string sqlWithPassword = @"
UPDATE dbo.Users
SET
    UserName = @UserName,
    DisplayName = @DisplayName,
    Role = @Role,
    IsActive = @IsActive,
    MustChangePassword = @MustChangePassword,
    PasswordHash = @PasswordHash,
    PasswordSalt = @PasswordSalt,
    HashAlgorithm = N'SHA2_512',
    UpdatedAt = SYSUTCDATETIME(),
    UpdatedBy = @UpdatedBy
WHERE UserId = @UserId;";

            await using var cmd = new SqlCommand(sqlWithPassword, connection);
            AddUserUpdateParameters(cmd, model, updatedBy);
            cmd.Parameters.Add(new SqlParameter("@PasswordHash", hash));
            cmd.Parameters.Add(new SqlParameter("@PasswordSalt", salt));
            return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
        }

        const string sql = @"
UPDATE dbo.Users
SET
    UserName = @UserName,
    DisplayName = @DisplayName,
    Role = @Role,
    IsActive = @IsActive,
    MustChangePassword = @MustChangePassword,
    UpdatedAt = SYSUTCDATETIME(),
    UpdatedBy = @UpdatedBy
WHERE UserId = @UserId;";

        await using var updateCmd = new SqlCommand(sql, connection);
        AddUserUpdateParameters(updateCmd, model, updatedBy);
        return await updateCmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeactivateAsync(int userId, int? updatedBy, CancellationToken cancellationToken = default)
    {
        const string sql = @"
UPDATE dbo.Users
SET IsActive = 0, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @UpdatedBy
WHERE UserId = @UserId;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserId", userId));
        cmd.Parameters.Add(new SqlParameter("@UpdatedBy", (object?)updatedBy ?? DBNull.Value));
        return await cmd.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<(bool Success, string? Error)> DeleteAsync(int userId, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);
            await using var cmd = new SqlCommand("DELETE FROM dbo.Users WHERE UserId = @UserId;", connection);
            cmd.Parameters.Add(new SqlParameter("@UserId", userId));
            var rows = await cmd.ExecuteNonQueryAsync(cancellationToken);
            return rows > 0 ? (true, null) : (false, "User not found.");
        }
        catch (SqlException ex) when (ex.Number is 547)
        {
            return (false, "User cannot be deleted because related records exist. Deactivate the user instead.");
        }
    }

    public async Task<(AppUser? User, string? FailureReason)> AuthenticateAsync(
        string userName,
        string password,
        string? ipAddress,
        string module,
        CancellationToken cancellationToken = default)
    {
        var resolvedModule = AppModules.Normalize(module);
        var user = await FindByUserNameAsync(userName, resolvedModule, cancellationToken);
        if (user is null)
        {
            await LogLoginEventAsync(null, userName, false, "User not found", ipAddress, resolvedModule, cancellationToken);
            return (null, "Invalid user name or password.");
        }

        if (!user.IsActive)
        {
            await LogLoginEventAsync(user.UserId, userName, false, "Inactive user", ipAddress, resolvedModule, cancellationToken);
            return (null, "This account is inactive.");
        }

        if (!string.Equals(user.HashAlgorithm, "SHA2_512", StringComparison.OrdinalIgnoreCase))
        {
            await LogLoginEventAsync(user.UserId, userName, false, "Unsupported hash algorithm", ipAddress, resolvedModule, cancellationToken);
            return (null, "Account password format is not supported.");
        }

        if (!PasswordHasher.Verify(password, user.PasswordSalt, user.PasswordHash))
        {
            await LogLoginEventAsync(user.UserId, userName, false, "Invalid password", ipAddress, resolvedModule, cancellationToken);
            return (null, "Invalid user name or password.");
        }

        await MarkLoginSuccessAsync(user.UserId, resolvedModule, cancellationToken);
        await LogLoginEventAsync(user.UserId, userName, true, null, ipAddress, resolvedModule, cancellationToken);
        return (user, null);
    }

    private static void AddUserUpdateParameters(SqlCommand cmd, UserFormModel model, int? updatedBy)
    {
        cmd.Parameters.Add(new SqlParameter("@UserId", model.UserId));
        cmd.Parameters.Add(new SqlParameter("@UserName", model.UserName.Trim()));
        cmd.Parameters.Add(new SqlParameter("@DisplayName", (object?)model.DisplayName ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@Role", model.Role));
        cmd.Parameters.Add(new SqlParameter("@IsActive", model.IsActive));
        cmd.Parameters.Add(new SqlParameter("@MustChangePassword", model.MustChangePassword));
        cmd.Parameters.Add(new SqlParameter("@UpdatedBy", (object?)updatedBy ?? DBNull.Value));
    }

    private static AppUser MapAppUser(SqlDataReader reader)
    {
        return new AppUser
        {
            UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
            UserName = reader.GetString(reader.GetOrdinal("UserName")),
            DisplayName = reader.IsDBNull(reader.GetOrdinal("DisplayName")) ? null : reader.GetString(reader.GetOrdinal("DisplayName")),
            Role = reader.GetString(reader.GetOrdinal("Role")),
            MustChangePassword = reader.GetBoolean(reader.GetOrdinal("MustChangePassword")),
            PasswordHash = (byte[])reader["PasswordHash"],
            PasswordSalt = (byte[])reader["PasswordSalt"],
            HashAlgorithm = reader.GetString(reader.GetOrdinal("HashAlgorithm")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive"))
        };
    }

    private async Task MarkLoginSuccessAsync(int userId, string module, CancellationToken cancellationToken)
    {
        const string sql = @"UPDATE dbo.Users SET LastLoginAt = SYSUTCDATETIME() WHERE UserId = @UserId;";
        await using var connection = _connectionFactory.CreateConnection(module);
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserId", userId));
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task LogLoginEventAsync(
        int? userId,
        string userNameAttempt,
        bool succeeded,
        string? failureReason,
        string? ipAddress,
        string module,
        CancellationToken cancellationToken)
    {
        const string sql = @"
INSERT INTO dbo.LoginEvents (UserId, UserNameAttempt, Succeeded, FailureReason, IpAddress)
VALUES (@UserId, @UserNameAttempt, @Succeeded, @FailureReason, @IpAddress);";

        await using var connection = _connectionFactory.CreateConnection(module);
        await connection.OpenAsync(cancellationToken);
        await using var cmd = new SqlCommand(sql, connection);
        cmd.Parameters.Add(new SqlParameter("@UserId", (object?)userId ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@UserNameAttempt", userNameAttempt));
        cmd.Parameters.Add(new SqlParameter("@Succeeded", succeeded));
        cmd.Parameters.Add(new SqlParameter("@FailureReason", (object?)failureReason ?? DBNull.Value));
        cmd.Parameters.Add(new SqlParameter("@IpAddress", (object?)ipAddress ?? DBNull.Value));
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
