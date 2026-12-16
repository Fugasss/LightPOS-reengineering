#nullable enable
using System.Threading;
using System.Threading.Tasks;
using LightPOS.Data;
using LightPOS.Presentation;
using Microsoft.EntityFrameworkCore;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>Brings the database to the newest migration before the login window lists the users.</summary>
    public sealed class DatabaseStartup(LightPosDbContext database) : IApplicationStartup
    {
        public Task InitializeAsync(CancellationToken cancellationToken = default) => database.Database.MigrateAsync(cancellationToken);
    }
}
