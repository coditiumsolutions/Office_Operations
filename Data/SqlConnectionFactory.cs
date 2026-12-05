using Microsoft.Data.SqlClient;
using Recipts_Verification.Models;

namespace Recipts_Verification.Data;

public class SqlConnectionFactory
{
    private readonly string _auditConnectionString;
    private readonly string _propertyTaxConnectionString;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public SqlConnectionFactory(IConfiguration configuration, IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
        _auditConnectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
        _propertyTaxConnectionString = configuration.GetConnectionString("PropertyTaxConnection")
            ?? throw new InvalidOperationException("Connection string 'PropertyTaxConnection' is not configured.");
    }

    public SqlConnection CreateConnection(string? module = null)
    {
        var resolved = ResolveModule(module);
        var connectionString = string.Equals(resolved, AppModules.PropertyTax, StringComparison.Ordinal)
            ? _propertyTaxConnectionString
            : _auditConnectionString;
        return new SqlConnection(connectionString);
    }

    public string ResolveModule(string? module = null)
    {
        if (AppModules.IsValid(module))
        {
            return AppModules.Normalize(module!);
        }

        var claim = _httpContextAccessor.HttpContext?.User?.FindFirst(AppModules.ClaimType)?.Value;
        if (AppModules.IsValid(claim))
        {
            return AppModules.Normalize(claim!);
        }

        return AppModules.ReceiptVerification;
    }
}
