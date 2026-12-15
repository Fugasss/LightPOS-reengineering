using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LightPOS.Data;

/// <summary>Used only by the dotnet-ef tool to create migrations; the application configures its own path.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LightPosDbContext>
{
    public LightPosDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LightPosDbContext>().UseSqlite("Data Source=design-time.db").Options);
}
