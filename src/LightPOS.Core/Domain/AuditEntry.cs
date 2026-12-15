namespace LightPOS.Core.Domain;

/// <summary>What an audit record is about.</summary>
public enum AuditAction
{
    Login,
    LoginFailed,
    LogOut,
    CompleteSale,
    CreateUser,
    ModifyUser,
    DeactivateUser,
    CreateCategory,
    EditCategory,
    RemoveCategory,
    CreateProduct,
    EditProduct,
    RemoveProduct,
}

/// <summary>One audit record. The time is UTC.</summary>
public sealed record AuditEntry(DateTimeOffset TimestampUtc, int? UserId, AuditAction Action, string Description);
