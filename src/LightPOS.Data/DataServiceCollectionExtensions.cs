using LightPOS.Core.Abstractions;
using LightPOS.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LightPOS.Data;

public static class DataServiceCollectionExtensions
{
    /// <summary>Registers the database, the unit of work and the repositories, one set per scope.</summary>
    public static IServiceCollection AddLightPosData(this IServiceCollection services, string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        services.AddDbContext<LightPosDbContext>(options => options.UseSqlite($"Data Source={databasePath}"));
        services.AddScoped<EfUnitOfWork>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<EfUnitOfWork>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISignInAttemptRepository, SignInAttemptRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ISaleRepository, SaleRepository>();
        services.AddScoped<IAuditLog, AuditLog>();
        return services;
    }
}
