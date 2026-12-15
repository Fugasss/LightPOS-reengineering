namespace LightPOS.Core.Domain;

/// <summary>
/// What a user may do. The values are those of the legacy application, so that the legacy
/// importer can copy them unchanged.
/// </summary>
[Flags]
public enum Permissions
{
    None = 0,
    DoSale = 1 << 0,
    PrintReceipt = 1 << 1,
    CreateUser = 1 << 2,
    RemoveUser = 1 << 3,
    ModifyUser = 1 << 4,
    ApplyDiscount = 1 << 5,
    CreateProducts = 1 << 6,
    ModifyProducts = 1 << 7,
    RemoveProducts = 1 << 8,

    /// <summary>The three user permissions together; whoever has them is an administrator.</summary>
    ManageUsers = CreateUser | RemoveUser | ModifyUser,

    All = DoSale | PrintReceipt | ManageUsers | ApplyDiscount | CreateProducts | ModifyProducts | RemoveProducts,
}
