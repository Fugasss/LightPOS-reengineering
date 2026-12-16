using LightPOS.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LightPOS.Data;

public sealed class LightPosDbContext(DbContextOptions<LightPosDbContext> options) : DbContext(options)
{
    internal DbSet<UserEntity> Users => Set<UserEntity>();

    internal DbSet<SignInAttemptEntity> SignInAttempts => Set<SignInAttemptEntity>();

    internal DbSet<CategoryEntity> Categories => Set<CategoryEntity>();

    internal DbSet<ProductEntity> Products => Set<ProductEntity>();

    internal DbSet<SaleEntity> Sales => Set<SaleEntity>();

    internal DbSet<AuditEntryEntity> AuditEntries => Set<AuditEntryEntity>();

    internal DbSet<LegacyImportEntity> LegacyImports => Set<LegacyImportEntity>();

    internal DbSet<LegacySaleEntity> LegacySales => Set<LegacySaleEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>(user =>
        {
            user.ToTable("Users", t => t.HasCheckConstraint("CK_Users_UserName", "length(trim(UserName)) > 0"));
            user.Property(u => u.UserName).HasMaxLength(50).UseCollation("NOCASE");
            user.HasIndex(u => u.UserName).IsUnique();
        });

        modelBuilder.Entity<SignInAttemptEntity>(attempt =>
        {
            attempt.ToTable("SignInAttempts", t => t.HasCheckConstraint("CK_SignInAttempts_Failures", "Failures > 0"));
            attempt.HasKey(a => a.UserNameKey);
            attempt.Property(a => a.UserNameKey).HasMaxLength(64);
        });

        modelBuilder.Entity<CategoryEntity>(category =>
        {
            category.ToTable("Categories", t => t.HasCheckConstraint("CK_Categories_TaxRate", "TaxRateBasisPoints >= 0 AND TaxRateBasisPoints < 10000"));
            category.Property(c => c.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<ProductEntity>(product =>
        {
            product.ToTable("Products", t => t.HasCheckConstraint("CK_Products_UnitPrice", "UnitPriceCents > 0"));
            product.Property(p => p.Barcode).HasMaxLength(64);
            product.Property(p => p.Name).HasMaxLength(200);
            product.HasIndex(p => p.Barcode).IsUnique();
            product.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SaleEntity>(sale =>
        {
            sale.ToTable("Sales", t =>
            {
                t.HasCheckConstraint("CK_Sales_Amount", "AmountCents > 0 AND AmountCents = TotalCents");
                t.HasCheckConstraint("CK_Sales_Change", "ReceivedCents >= AmountCents AND ChangeCents = ReceivedCents - AmountCents");
            });
            sale.Property(s => s.CashierName).HasMaxLength(50);
            sale.Property(s => s.PaymentReference).HasMaxLength(100);
            sale.HasOne<UserEntity>().WithMany().HasForeignKey(s => s.CashierId).OnDelete(DeleteBehavior.Restrict);
            sale.HasMany(s => s.Lines).WithOne().HasForeignKey(l => l.SaleId).OnDelete(DeleteBehavior.Cascade);
            sale.HasIndex(s => s.CreatedAtUtcMs);
        });

        modelBuilder.Entity<SaleLineEntity>(line =>
        {
            line.ToTable("SaleLines", t =>
            {
                t.HasCheckConstraint("CK_SaleLines_Quantity", "Quantity >= 1");
                t.HasCheckConstraint("CK_SaleLines_UnitPrice", "UnitPriceCents > 0");
            });
            line.Property(l => l.ProductName).HasMaxLength(200);
            line.Property(l => l.Barcode).HasMaxLength(64);
            line.HasIndex(l => new { l.SaleId, l.Position }).IsUnique();
        });

        modelBuilder.Entity<AuditEntryEntity>(entry =>
        {
            entry.ToTable("AuditEntries");
            entry.Property(a => a.Action).HasMaxLength(40);
            entry.HasOne<UserEntity>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
            entry.HasIndex(a => a.TimestampUtcMs);
        });

        modelBuilder.Entity<LegacyImportEntity>(import =>
        {
            import.ToTable("LegacyImports");
            import.Property(i => i.SourceSha256).HasMaxLength(64);
            import.HasIndex(i => i.SourceSha256).IsUnique();
        });

        modelBuilder.Entity<LegacySaleEntity>(sale =>
        {
            sale.ToTable("LegacySales");
            sale.HasOne<UserEntity>().WithMany().HasForeignKey(s => s.CashierId).OnDelete(DeleteBehavior.Restrict);
            sale.HasIndex(s => s.LegacySaleId).IsUnique();
        });
    }
}
