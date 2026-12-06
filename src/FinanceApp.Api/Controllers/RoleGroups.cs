namespace FinanceApp.Api.Controllers;

/// <summary>Role lists for [Authorize(Roles = ...)]. The role claim carries the enum name.</summary>
internal static class RoleGroups
{
    /// <summary>Everyone except the Cashier: stock management, cost data, reports, payments.</summary>
    public const string BackOffice = "Host,Admin,Staff";

    /// <summary>The manager (workspace owner or admin): adds and edits items, receives stock, makes barcodes.</summary>
    public const string Management = "Host,Admin";
}
