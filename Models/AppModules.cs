namespace Recipts_Verification.Models;

/// <summary>
/// Registry of independent app interfaces. Add a new entry here to introduce a third project.
/// </summary>
public sealed record AppModuleDefinition(
    string Key,
    string DisplayName,
    string AreaName,
    string RoutePrefix,
    string LoginAction);

public static class AppModules
{
    public const string ClaimType = "AppModule";

    public const string PropertyTax = "PropertyTax";
    public const string ReceiptVerification = "ReceiptVerification";

    public const string PropertyTaxDisplay = "Property Tax";
    public const string ReceiptVerificationDisplay = "Receipt Verification";

    public static readonly IReadOnlyList<AppModuleDefinition> All =
    [
        new(
            Key: ReceiptVerification,
            DisplayName: ReceiptVerificationDisplay,
            AreaName: "Receipts",
            RoutePrefix: "Receipts",
            LoginAction: "LoginReceipt"),
        new(
            Key: PropertyTax,
            DisplayName: PropertyTaxDisplay,
            AreaName: "Tax",
            RoutePrefix: "Tax",
            LoginAction: "LoginPropertyTax")
    ];

    public static readonly IReadOnlyList<(string Value, string Text)> Options =
        All.Select(m => (m.Key, m.DisplayName)).ToList();

    public static AppModuleDefinition? Find(string? key) =>
        All.FirstOrDefault(m => string.Equals(m.Key, key, StringComparison.OrdinalIgnoreCase));

    public static AppModuleDefinition? FindByArea(string? area) =>
        All.FirstOrDefault(m => string.Equals(m.AreaName, area, StringComparison.OrdinalIgnoreCase)
            || string.Equals(m.RoutePrefix, area, StringComparison.OrdinalIgnoreCase));

    public static bool IsValid(string? module) => Find(module) is not null;

    public static string Normalize(string module) =>
        Find(module)?.Key ?? ReceiptVerification;

    public static string ToDisplayName(string? module) =>
        Find(module)?.DisplayName ?? ReceiptVerificationDisplay;

    public static string GetHomePath(string? module)
    {
        var def = Find(module) ?? Find(ReceiptVerification)!;
        return "/" + def.RoutePrefix;
    }
}
