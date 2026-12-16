using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;
using LightPOS.Core.Sales;

namespace LightPOS.UnitTests.Fakes;

internal sealed class FixedClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;
}

internal sealed class FakeCurrentUser : ICurrentUser
{
    public int? UserId { get; private set; }

    public void SignIn(User user) => UserId = user.Id;

    public void SignOut() => UserId = null;
}

/// <summary>A readable, deterministic hash for tests; "legacy:" hashes ask for a rehash.</summary>
internal sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => "hash:" + password;

    public PasswordVerification Verify(string password, string storedHash) => storedHash switch
    {
        _ when storedHash == "hash:" + password => PasswordVerification.Succeeded,
        _ when storedHash == "legacy:" + password => PasswordVerification.SucceededNeedsRehash,
        _ => PasswordVerification.Failed,
    };
}

/// <summary>
/// The repositories and the unit of work over one in-memory store. Writes are staged and become
/// visible on SaveChangesAsync, like a database transaction; FailNextSave simulates a failure.
/// </summary>
internal sealed class InMemoryStore : IUnitOfWork, IUserRepository, ICategoryRepository, IProductRepository, ISaleRepository, IAuditLog, ISignInAttemptRepository
{
    private readonly List<Action> _pending = [];
    private int _nextId = 100;

    public List<User> Users { get; } = [];

    public List<Category> Categories { get; } = [];

    public List<Product> Products { get; } = [];

    public List<Sale> Sales { get; } = [];

    public List<AuditEntry> Audit { get; } = [];

    public Dictionary<string, SignInAttempts> Attempts { get; } = [];

    public int Saves { get; private set; }

    public bool FailNextSave { get; set; }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (FailNextSave)
        {
            FailNextSave = false;
            _pending.Clear();
            throw new InvalidOperationException("Simulated database failure.");
        }

        foreach (var write in _pending) write();
        _pending.Clear();
        Saves++;
        return Task.CompletedTask;
    }

    Task<IReadOnlyList<User>> IUserRepository.ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<User>>(Users.ToList());

    Task<User?> IUserRepository.FindByIdAsync(int id, CancellationToken ct) => Task.FromResult(Users.FirstOrDefault(u => u.Id == id));

    public Task<User?> FindByNameAsync(string userName, CancellationToken ct = default) =>
        Task.FromResult(Users.FirstOrDefault(u => string.Equals(u.UserName, userName.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task<User> AddAsync(User user, CancellationToken ct = default)
    {
        var stored = user.WithId(_nextId++);
        _pending.Add(() => Users.Add(stored));
        return Task.FromResult(stored);
    }

    public Task UpdateAsync(User user, CancellationToken ct = default)
    {
        _pending.Add(() => Users[Users.FindIndex(u => u.Id == user.Id)] = user);
        return Task.CompletedTask;
    }

    public Task<SignInAttempts?> FindAsync(string userNameKey, CancellationToken ct = default) =>
        Task.FromResult(Attempts.GetValueOrDefault(userNameKey));

    public Task SaveAsync(SignInAttempts attempts, CancellationToken ct = default)
    {
        _pending.Add(() => Attempts[attempts.UserNameKey] = attempts);
        return Task.CompletedTask;
    }

    Task ISignInAttemptRepository.RemoveAsync(string userNameKey, CancellationToken ct)
    {
        _pending.Add(() => Attempts.Remove(userNameKey));
        return Task.CompletedTask;
    }

    Task<IReadOnlyList<Category>> ICategoryRepository.ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Category>>(Categories.ToList());

    Task<Category?> ICategoryRepository.FindByIdAsync(int id, CancellationToken ct) => Task.FromResult(Categories.FirstOrDefault(c => c.Id == id));

    public Task<Category> AddAsync(Category category, CancellationToken ct = default)
    {
        var stored = category with { Id = _nextId++ };
        _pending.Add(() => Categories.Add(stored));
        return Task.FromResult(stored);
    }

    public Task UpdateAsync(Category category, CancellationToken ct = default)
    {
        _pending.Add(() => Categories[Categories.FindIndex(c => c.Id == category.Id)] = category);
        return Task.CompletedTask;
    }

    Task ICategoryRepository.RemoveAsync(int id, CancellationToken ct)
    {
        _pending.Add(() => Categories.RemoveAll(c => c.Id == id));
        return Task.CompletedTask;
    }

    Task<IReadOnlyList<Product>> IProductRepository.ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Product>>(Products.ToList());

    Task<Product?> IProductRepository.FindByIdAsync(int id, CancellationToken ct) => Task.FromResult(Products.FirstOrDefault(p => p.Id == id));

    public Task<Product?> FindByBarcodeAsync(string barcode, CancellationToken ct = default) =>
        Task.FromResult(Products.FirstOrDefault(p => p.Barcode == barcode.Trim()));

    public Task<Product> AddAsync(Product product, CancellationToken ct = default)
    {
        var stored = product with { Id = _nextId++ };
        _pending.Add(() => Products.Add(stored));
        return Task.FromResult(stored);
    }

    public Task UpdateAsync(Product product, CancellationToken ct = default)
    {
        _pending.Add(() => Products[Products.FindIndex(p => p.Id == product.Id)] = product);
        return Task.CompletedTask;
    }

    Task IProductRepository.RemoveAsync(int id, CancellationToken ct)
    {
        _pending.Add(() => Products.RemoveAll(p => p.Id == id));
        return Task.CompletedTask;
    }

    public Task<Sale> AddAsync(Sale sale, CancellationToken ct = default)
    {
        var stored = sale.WithId(_nextId++);
        _pending.Add(() => Sales.Add(stored));
        return Task.FromResult(stored);
    }

    Task<IReadOnlyList<Sale>> ISaleRepository.ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Sale>>(Sales.ToList());

    public Task AddAsync(AuditEntry entry, CancellationToken ct = default)
    {
        _pending.Add(() => Audit.Add(entry));
        return Task.CompletedTask;
    }

    Task<IReadOnlyList<AuditEntry>> IAuditLog.ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<AuditEntry>>(Audit.ToList());

    /// <summary>Puts a user straight into the store, as if it had been saved earlier.</summary>
    public User Seed(User user)
    {
        Users.Add(user);
        return user;
    }
}

internal sealed class FakeGateway(CardPaymentStatus status) : IPaymentGateway
{
    public List<CardPaymentRequest> Requests { get; } = [];

    public Task<CardPaymentResult> ChargeAsync(CardPaymentRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return Task.FromResult(new CardPaymentResult(status, status == CardPaymentStatus.Approved ? "txn-" + Requests.Count : null, status.ToString()));
    }
}

internal sealed class FakeReceiptPrinter : IReceiptPrinter
{
    public List<Sale> Printed { get; } = [];

    public Task PrintAsync(Sale sale, CancellationToken cancellationToken = default)
    {
        Printed.Add(sale);
        return Task.CompletedTask;
    }
}
