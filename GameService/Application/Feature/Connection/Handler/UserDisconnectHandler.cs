using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;

namespace Application.Feature.Connection.Handler
{
    public class UserDisconnectHandler : IHandler<UserDisconnectCommand>
    {
        #region Attributes
        private readonly IConnectionManager connectionManager;
        private readonly SessionUnloadScheduler sessionUnloadScheduler;
        #endregion

        #region Properties
        #endregion

        public UserDisconnectHandler(
            IConnectionManager connectionManager,
            SessionUnloadScheduler sessionUnloadScheduler)
        {
            this.connectionManager = connectionManager;
            this.sessionUnloadScheduler = sessionUnloadScheduler;
        }

        #region Methods
        public Task Handle(
            UserDisconnectCommand command)
        {
            // A replaced (stale) connection leaving cannot orphan the player; only the live one starts the grace timer
            if (connectionManager.Remove(command.UserID, command.ConnectionID))
                sessionUnloadScheduler.Schedule(command.UserID);

            return Task.CompletedTask;
        }
        #endregion
    }
}
