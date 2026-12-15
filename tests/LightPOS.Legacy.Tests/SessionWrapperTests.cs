using System;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public class SessionWrapperTests : IDisposable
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
        public void Legacy_SessionWrapper_ClosesTheSharedSessionFactory()
        {
            var shared = DataManager.SessionFactory;
            Assert.False(shared.IsClosed);

            DataManager.AddCategory(new Category { Name = "Drinks" });

            Assert.True(shared.IsClosed);
        }

        [Fact]
        public void Legacy_ClosedSessionFactory_IsStillUsedAndStillWorks()
        {
            DataManager.AddCategory(new Category { Name = "First" });
            Assert.True(DataManager.SessionFactory.IsClosed);

            DataManager.AddCategory(new Category { Name = "Second" });

            Assert.Equal(2, DataManager.GetCategories().Count);
        }
    }
}
