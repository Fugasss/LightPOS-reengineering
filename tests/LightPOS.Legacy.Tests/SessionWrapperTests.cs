using System;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public sealed class SessionWrapperTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();

        public void Dispose() => _db.Dispose();

        [Fact]
        public void Legacy_SessionWrapper_CommitsWhenTheBlockThrows()
        {
            Assert.Throws<InvalidOperationException>(FailInsideUnitOfWork);

            // The transaction was committed by Dispose although the block failed (finding A3).
            Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM Categories WHERE Name = 'Half-done'"));
        }

        private static void FailInsideUnitOfWork()
        {
            using (DataManager.SessionFactory.OpenSessionWithTransaction(out var session))
            {
                session.SaveOrUpdate(new Category { Name = "Half-done", Tax = 0.1m });
                throw new InvalidOperationException("failure in the middle of the unit of work");
            }
        }

        [Fact]
        public void SharedSessionFactory_StaysOpenAfterUse()
        {
            var shared = DataManager.SessionFactory;

            // One call through SessionTransactionWrapper and one through a using block of DataManager.
            DataManager.AddCategory(new Category { Name = "Drinks" });
            DataManager.GetProducts();

            // A3: both used to dispose the factory that every later call shares. NHibernate 4
            // tolerated it; NHibernate 5 throws ObjectDisposedException on the next call.
            Assert.False(shared.IsClosed);
            Assert.Single(DataManager.GetCategories());
        }
    }
}
