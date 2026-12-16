using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;
using LightPOS.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LightPOS.Data.Repositories;

internal sealed class UserRepository(LightPosDbContext db, EfUnitOfWork unitOfWork) : IUserRepository
{
    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.Users.AsNoTracking().OrderBy(u => u.Id).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(u => u.ToDomain()).ToList();

    public async Task<User?> FindByIdAsync(int id, CancellationToken cancellationToken = default) =>
        (await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, cancellationToken).ConfigureAwait(false))?.ToDomain();

    // The column has the NOCASE collation, so this comparison ignores case.
    public async Task<User?> FindByNameAsync(string userName, CancellationToken cancellationToken = default) =>
        (await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserName == userName.Trim(), cancellationToken).ConfigureAwait(false))?.ToDomain();

    public async Task<User> AddAsync(User user, CancellationToken cancellationToken = default)
    {
        var entity = new UserEntity { UserName = user.UserName, PasswordHash = user.PasswordHash };
        user.CopyTo(entity);
        db.Users.Add(entity);
        await unitOfWork.FlushAsync(cancellationToken).ConfigureAwait(false);
        return user.WithId(entity.Id);
    }

    public async Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        var entity = await db.Users.FindAsync([user.Id], cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"User {user.Id} does not exist.");
        user.CopyTo(entity);
    }
}

internal sealed class SignInAttemptRepository(LightPosDbContext db) : ISignInAttemptRepository
{
    public async Task<SignInAttempts?> FindAsync(string userNameKey, CancellationToken cancellationToken = default)
    {
        var entity = await db.SignInAttempts.FindAsync([userNameKey], cancellationToken).ConfigureAwait(false);
        return entity is null
            ? null
            : new SignInAttempts(entity.UserNameKey, entity.Failures, entity.BlockedUntilUtcMs is long ms ? Units.FromUnixMs(ms) : null);
    }

    public async Task SaveAsync(SignInAttempts attempts, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempts);
        var entity = await db.SignInAttempts.FindAsync([attempts.UserNameKey], cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            entity = new SignInAttemptEntity { UserNameKey = attempts.UserNameKey };
            db.SignInAttempts.Add(entity);
        }

        entity.Failures = attempts.Failures;
        entity.BlockedUntilUtcMs = attempts.BlockedUntilUtc is { } until ? Units.ToUnixMs(until) : null;
    }

    public async Task RemoveAsync(string userNameKey, CancellationToken cancellationToken = default)
    {
        var entity = await db.SignInAttempts.FindAsync([userNameKey], cancellationToken).ConfigureAwait(false);
        if (entity is not null) db.SignInAttempts.Remove(entity);
    }
}

internal sealed class CategoryRepository(LightPosDbContext db, EfUnitOfWork unitOfWork) : ICategoryRepository
{
    public async Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.Categories.AsNoTracking().OrderBy(c => c.Id).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(c => c.ToDomain()).ToList();

    public async Task<Category?> FindByIdAsync(int id, CancellationToken cancellationToken = default) =>
        (await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false))?.ToDomain();

    public async Task<Category> AddAsync(Category category, CancellationToken cancellationToken = default)
    {
        var entity = new CategoryEntity { Name = category.Name };
        category.CopyTo(entity);
        db.Categories.Add(entity);
        await unitOfWork.FlushAsync(cancellationToken).ConfigureAwait(false);
        return category with { Id = entity.Id };
    }

    public async Task UpdateAsync(Category category, CancellationToken cancellationToken = default)
    {
        var entity = await db.Categories.FindAsync([category.Id], cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Category {category.Id} does not exist.");
        category.CopyTo(entity);
    }

    public async Task RemoveAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await db.Categories.FindAsync([id], cancellationToken).ConfigureAwait(false);
        if (entity is not null) db.Categories.Remove(entity);
    }
}

internal sealed class ProductRepository(LightPosDbContext db, EfUnitOfWork unitOfWork) : IProductRepository
{
    public async Task<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.Products.AsNoTracking().Include(p => p.Category).OrderBy(p => p.Id).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(p => p.ToDomain()).ToList();

    public async Task<Product?> FindByIdAsync(int id, CancellationToken cancellationToken = default) =>
        (await db.Products.AsNoTracking().Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false))?.ToDomain();

    public async Task<Product?> FindByBarcodeAsync(string barcode, CancellationToken cancellationToken = default) =>
        (await db.Products.AsNoTracking().Include(p => p.Category).FirstOrDefaultAsync(p => p.Barcode == barcode.Trim(), cancellationToken).ConfigureAwait(false))?.ToDomain();

    public async Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        var entity = new ProductEntity { Barcode = product.Barcode, Name = product.Name };
        product.CopyTo(entity);
        db.Products.Add(entity);
        await unitOfWork.FlushAsync(cancellationToken).ConfigureAwait(false);
        return product with { Id = entity.Id };
    }

    public async Task UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        var entity = await db.Products.FindAsync([product.Id], cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Product {product.Id} does not exist.");
        product.CopyTo(entity);
    }

    public async Task RemoveAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await db.Products.FindAsync([id], cancellationToken).ConfigureAwait(false);
        if (entity is not null) db.Products.Remove(entity);
    }
}

internal sealed class SaleRepository(LightPosDbContext db, EfUnitOfWork unitOfWork) : ISaleRepository
{
    public async Task<Sale> AddAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        var entity = sale.ToEntity();
        db.Sales.Add(entity);
        await unitOfWork.FlushAsync(cancellationToken).ConfigureAwait(false);
        return sale.WithId(entity.Id);
    }

    public async Task<IReadOnlyList<Sale>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.Sales.AsNoTracking().Include(s => s.Lines).OrderBy(s => s.CreatedAtUtcMs).ThenBy(s => s.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false)).Select(s => s.ToDomain()).ToList();
}

internal sealed class AuditLog(LightPosDbContext db) : IAuditLog
{
    public Task AddAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        db.AuditEntries.Add(new AuditEntryEntity
        {
            TimestampUtcMs = Units.ToUnixMs(entry.TimestampUtc),
            UserId = entry.UserId,
            Action = entry.Action.ToString(),
            Description = entry.Description,
        });
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<AuditEntry>> ListAsync(CancellationToken cancellationToken = default) =>
        (await db.AuditEntries.AsNoTracking().OrderBy(a => a.Id).ToListAsync(cancellationToken).ConfigureAwait(false)).Select(a => a.ToDomain()).ToList();
}
