using System.Globalization;
using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;

namespace LightPOS.Core.Application;

public sealed record SalesOptions(string Currency);

/// <summary>
/// Completes sales. A sale needs the DoSale permission and a receipt the PrintReceipt permission
/// (S3). A declined or failed payment stores nothing and leaves the cart as it was; the service
/// never changes the cart. Every completed sale is audited (S6).
/// </summary>
public sealed class SaleService(
    ISaleRepository sales,
    Authorizer authorizer,
    AuditWriter audit,
    IUnitOfWork unitOfWork,
    IClock clock,
    IPaymentGateway gateway,
    IReceiptPrinter receiptPrinter,
    SalesOptions options)
{
    public async Task<Result<Sale>> PayCashAsync(Cart cart, decimal received, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cart);
        var cashier = await RequireSellableAsync(cart, cancellationToken).ConfigureAwait(false);
        if (!cashier.IsSuccess) return Result.Failure<Sale>(cashier.Error!);
        if (received < cart.Total)
            return Result.Failure<Sale>(new ServiceError(ErrorCode.InsufficientCash,
                $"The cash received ({Money(received)}) is less than the total ({Money(cart.Total)})."));

        return await StoreAsync(Sale.Complete(cart, clock.UtcNow, cashier.Value, Payment.Cash(cart.Total, received)), cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<Sale>> PayByCardAsync(Cart cart, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cart);
        var cashier = await RequireSellableAsync(cart, cancellationToken).ConfigureAwait(false);
        if (!cashier.IsSuccess) return Result.Failure<Sale>(cashier.Error!);

        var request = new CardPaymentRequest(cart.Total, options.Currency, Guid.NewGuid().ToString("N"));
        var payment = await gateway.ChargeAsync(request, cancellationToken).ConfigureAwait(false);
        switch (payment.Status)
        {
            case CardPaymentStatus.Declined:
                return Result.Failure<Sale>(new ServiceError(ErrorCode.PaymentDeclined, $"The card payment was declined: {payment.Message}"));
            case CardPaymentStatus.Failed:
                return Result.Failure<Sale>(new ServiceError(ErrorCode.PaymentFailed, $"The card payment failed: {payment.Message}"));
        }

        if (string.IsNullOrWhiteSpace(payment.Reference))
            return Result.Failure<Sale>(new ServiceError(ErrorCode.PaymentFailed, "The terminal approved the payment without a reference."));
        return await StoreAsync(Sale.Complete(cart, clock.UtcNow, cashier.Value, Payment.Card(cart.Total, payment.Reference)), cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> PrintReceiptAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sale);
        var actor = await authorizer.RequireAsync(Permissions.PrintReceipt, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return actor;
        await receiptPrinter.PrintAsync(sale, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<Result<User>> RequireSellableAsync(Cart cart, CancellationToken cancellationToken)
    {
        var cashier = await authorizer.RequireAsync(Permissions.DoSale, cancellationToken).ConfigureAwait(false);
        if (!cashier.IsSuccess) return cashier;
        return cart.IsEmpty
            ? Result.Failure<User>(new ServiceError(ErrorCode.EmptyCart, "The cart is empty."))
            : cashier;
    }

    private async Task<Result<Sale>> StoreAsync(Sale sale, CancellationToken cancellationToken)
    {
        var stored = await sales.AddAsync(sale, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(sale.CashierId, AuditAction.CompleteSale,
            $"{Money(sale.Total)} {options.Currency}, {sale.Payment.Method}, {sale.Lines.Sum(l => l.Quantity)} item(s)", cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(stored);
    }

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
