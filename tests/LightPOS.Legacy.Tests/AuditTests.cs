using System;
using System.Linq;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Objects;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public sealed class AuditTests : IDisposable
    {
        private readonly LegacyDatabase _db = new LegacyDatabase();

        public void Dispose() => _db.Dispose();

        private static User StoredUser(string name, UserPermission permissions = UserPermission.All)
        {
            var user = User.CreateUser(name, "password", permissions);
            DataManager.AddUser(user);
            return user;
        }

        [Fact]
        public void AddUser_StoresTheUserWithHashAndPermissions()
        {
            var user = StoredUser("Administrator");

            var stored = DataManager.GetUsers().Single();
            Assert.Equal("Administrator", stored.UserName);
            Assert.Equal(user.HashedPassword, stored.HashedPassword);
            Assert.Equal(UserPermission.All, stored.Permissions);
            Assert.True(stored.CheckPassword("password"));
            Assert.Equal(1, DataManager.GetNumberOfUsers());
        }

        [Fact]
        public void LogAction_StoresEventAndDescriptionForTheUser()
        {
            var user = StoredUser("Administrator");

            DataManager.LogAction(user, UserAction.Action.CreateProduct, "Water");

            var action = DataManager.GetUserWithActions(user.UserId).Actions.Single();
            Assert.Equal(UserAction.Action.CreateProduct, action.Event);
            Assert.Equal("Water", action.Description);
            Assert.Equal(user.UserId, _db.Scalar("SELECT User_id FROM UserActions"));
        }

        [Fact]
        public void LogAction_KeepsEarlierActions()
        {
            var user = StoredUser("Administrator");

            DataManager.LogAction(user, UserAction.Action.Login, "");
            DataManager.LogAction(user, UserAction.Action.LogOut, "");

            var events = DataManager.GetUserWithActions(user.UserId).Actions.Select(a => a.Event).ToList();
            Assert.Equal(new[] { UserAction.Action.Login, UserAction.Action.LogOut }, events);
        }

        [Fact]
        public void Legacy_LogAction_StoresTheEventAsItsName()
        {
            var user = StoredUser("Administrator");

            DataManager.LogAction(user, UserAction.Action.EditCategory, "x");

            Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM UserActions WHERE Event = 'EditCategory'"));
        }
    }
}
