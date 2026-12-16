using LightPOS.Core.Domain;
using LightPOS.Core.Sales;

namespace LightPOS.Core.Abstractions;

/// <summary>Writes of the repositories become visible together on <see cref="SaveChangesAsync"/>, or not at all.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IUserRepository
{
    Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default);

    Task<User?> FindByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Finds a user by name, ignoring case.</summary>
    Task<User?> FindByNameAsync(string userName, CancellationToken cancellationToken = default);

    Task<User> AddAsync(User user, CancellationToken cancellationToken = default);

    Task UpdateAsync(User user, CancellationToken cancellationToken = default);
}

/// <summary>Failed sign-ins per user name; part of the unit of work like the other repositories.</summary>
public interface ISignInAttemptRepository
{
    Task<SignInAttempts?> FindAsync(string userNameKey, CancellationToken cancellationToken = default);

    Task SaveAsync(SignInAttempts attempts, CancellationToken cancellationToken = default);

    Task RemoveAsync(string userNameKey, CancellationToken cancellationToken = default);
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken = default);

    Task<Category?> FindByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<Category> AddAsync(Category category, CancellationToken cancellationToken = default);

    Task UpdateAsync(Category category, CancellationToken cancellationToken = default);

    Task RemoveAsync(int id, CancellationToken cancellationToken = default);
}

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken = default);

    Task<Product?> FindByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<Product?> FindByBarcodeAsync(string barcode, CancellationToken cancellationToken = default);

    Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default);

    Task UpdateAsync(Product product, CancellationToken cancellationToken = default);

    Task RemoveAsync(int id, CancellationToken cancellationToken = default);
}

public interface ISaleRepository
{
    Task<Sale> AddAsync(Sale sale, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Sale>> ListAsync(CancellationToken cancellationToken = default);
}

public interface IAuditLog
{
    Task AddAsync(AuditEntry entry, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditEntry>> ListAsync(CancellationToken cancellationToken = default);
}
