using LightPOS.Core.Abstractions;
using LightPOS.Core.Domain;

namespace LightPOS.Core.Application;

/// <summary>
/// Products and categories. Each change checks its permission here (S3) and is audited with the
/// values it was given, not with what a form shows later (F6). A duplicate barcode is refused
/// before anything is written (F8).
/// </summary>
public sealed class CatalogService(
    IProductRepository products,
    ICategoryRepository categories,
    Authorizer authorizer,
    AuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<IReadOnlyList<Product>>> ListProductsAsync(CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.None, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<IReadOnlyList<Product>>(actor.Error!);
        return Result.Success<IReadOnlyList<Product>>((await products.ListAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    public async Task<Result<IReadOnlyList<Category>>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.None, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<IReadOnlyList<Category>>(actor.Error!);
        return Result.Success<IReadOnlyList<Category>>((await categories.ListAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    public async Task<Result<Category>> CreateCategoryAsync(string name, decimal taxRate, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.CreateProducts, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<Category>(actor.Error!);
        if (!TryCreate(() => new Category(0, name, taxRate), out var category, out var invalid)) return Result.Failure<Category>(invalid!);

        var created = await categories.AddAsync(category!, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.CreateCategory, created.Name, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(created);
    }

    public async Task<Result<Category>> UpdateCategoryAsync(int id, string name, decimal taxRate, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.ModifyProducts, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<Category>(actor.Error!);
        var existing = await categories.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null) return Result.Failure<Category>(NotFound("category"));
        if (!TryCreate(() => new Category(id, name, taxRate), out var category, out var invalid)) return Result.Failure<Category>(invalid!);

        await categories.UpdateAsync(category!, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.EditCategory, $"{existing.Name} -> {category!.Name} ({category.TaxRate})", cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(category);
    }

    /// <summary>Removes an unused category; a category that products use is refused.</summary>
    public async Task<Result> RemoveCategoryAsync(int id, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.RemoveProducts, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return actor;
        var existing = await categories.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null) return Result.Failure(ErrorCode.NotFound, "The category does not exist.");
        if ((await products.ListAsync(cancellationToken).ConfigureAwait(false)).Any(p => p.Category?.Id == id))
            return Result.Failure(ErrorCode.InUse, "Products still use this category.");

        await categories.RemoveAsync(id, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.RemoveCategory, existing.Name, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<Product>> CreateProductAsync(string barcode, string name, decimal unitPrice, int? categoryId, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.CreateProducts, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<Product>(actor.Error!);
        var built = await BuildProductAsync(0, barcode, name, unitPrice, categoryId, cancellationToken).ConfigureAwait(false);
        if (!built.IsSuccess) return built;

        var created = await products.AddAsync(built.Value, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.CreateProduct, $"{created.Name} ({created.Barcode})", cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(created);
    }

    public async Task<Result<Product>> UpdateProductAsync(int id, string barcode, string name, decimal unitPrice, int? categoryId, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.ModifyProducts, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return Result.Failure<Product>(actor.Error!);
        var existing = await products.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null) return Result.Failure<Product>(NotFound("product"));
        var built = await BuildProductAsync(id, barcode, name, unitPrice, categoryId, cancellationToken).ConfigureAwait(false);
        if (!built.IsSuccess) return built;

        await products.UpdateAsync(built.Value, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.EditProduct, $"{existing.Name} -> {built.Value.Name} ({built.Value.Barcode})", cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return built;
    }

    public async Task<Result> RemoveProductAsync(int id, CancellationToken cancellationToken = default)
    {
        var actor = await authorizer.RequireAsync(Permissions.RemoveProducts, cancellationToken).ConfigureAwait(false);
        if (!actor.IsSuccess) return actor;
        var existing = await products.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null) return Result.Failure(ErrorCode.NotFound, "The product does not exist.");

        await products.RemoveAsync(id, cancellationToken).ConfigureAwait(false);
        await audit.WriteAsync(actor.Value.Id, AuditAction.RemoveProduct, $"{existing.Name} ({existing.Barcode})", cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<Result<Product>> BuildProductAsync(int id, string barcode, string name, decimal unitPrice, int? categoryId, CancellationToken cancellationToken)
    {
        Category? category = null;
        if (categoryId is int cid)
        {
            category = await categories.FindByIdAsync(cid, cancellationToken).ConfigureAwait(false);
            if (category is null) return Result.Failure<Product>(NotFound("category"));
        }

        if (!TryCreate(() => new Product(id, barcode, name, unitPrice, category), out var product, out var invalid))
            return Result.Failure<Product>(invalid!);

        var sameBarcode = await products.FindByBarcodeAsync(product!.Barcode, cancellationToken).ConfigureAwait(false);
        if (sameBarcode is not null && sameBarcode.Id != id)
            return Result.Failure<Product>(new ServiceError(ErrorCode.DuplicateBarcode, $"The barcode {product.Barcode} belongs to {sameBarcode.Name}."));
        return Result.Success(product);
    }

    // The domain types validate in their constructors; their messages are meant for users.
    private static bool TryCreate<T>(Func<T> create, out T? value, out ServiceError? error)
    {
        try
        {
            value = create();
            error = null;
            return true;
        }
        catch (ArgumentException e)
        {
            value = default;
            // Keep the sentence for the user, without ".NET" details such as the parameter name.
            var message = e.Message.Split(Environment.NewLine)[0];
            var parameter = message.IndexOf(" (Parameter", StringComparison.Ordinal);
            error = new ServiceError(ErrorCode.Validation, parameter >= 0 ? message[..parameter] : message);
            return false;
        }
    }

    private static ServiceError NotFound(string what) => new(ErrorCode.NotFound, $"The {what} does not exist.");
}
