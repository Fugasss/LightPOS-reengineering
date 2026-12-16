namespace LightPOS.Core.Application;

public enum ErrorCode
{
    NotSignedIn,
    PermissionDenied,
    NotFound,
    Validation,
    DuplicateUserName,
    DuplicateBarcode,
    InvalidCredentials,
    LastAdministrator,
    InUse,
    EmptyCart,
    InsufficientCash,
    PaymentDeclined,
    PaymentFailed,
    TooManyAttempts,
    PasswordTooShort,
}

public sealed record ServiceError(ErrorCode Code, string Message);

/// <summary>The outcome of an application service call: expected failures are values, not exceptions.</summary>
public class Result
{
    protected Result(ServiceError? error) => Error = error;

    public ServiceError? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static Result Failure(ErrorCode code, string message) => new(new ServiceError(code, message));

    public static Result<T> Success<T>(T value) => new(value, null);

    public static Result<T> Failure<T>(ServiceError error) => new(default, error);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    internal Result(T? value, ServiceError? error) : base(error) => _value = value;

    /// <summary>The value of a successful result; throws for a failure.</summary>
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"No value: {Error!.Message}");
}
