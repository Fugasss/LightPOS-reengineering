using System;
using LightPOS.Core.Abstractions;
using NickAc.LightPOS.Backend.Data;
using NickAc.LightPOS.Backend.Utils;
using CoreUser = LightPOS.Core.Domain.User;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>
    /// Adapter between <see cref="ICurrentUser"/> and the static <c>GlobalStorage.CurrentUser</c>
    /// that the legacy forms still read. Both see the same user until the forms move to
    /// presenters (phase 6) and the static goes away.
    /// </summary>
    public sealed class LegacyCurrentUser : ICurrentUser
    {
        public int? UserId => GlobalStorage.CurrentUser?.UserId;

        public void SignIn(CoreUser user)
        {
            ArgumentNullException.ThrowIfNull(user);
            GlobalStorage.CurrentUser = DataManager.GetUser(user.Id)
                ?? throw new InvalidOperationException($"User {user.Id} is not in the legacy database.");
        }

        public void SignOut() => GlobalStorage.CurrentUser = null;
    }
}
