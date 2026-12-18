using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using Domain.Runtime.EntityDomain.Component;

namespace Application.Feature.Connection.Handler
{
    public class UserConnectHandler : IHandler<UserConnectCommand>
    {
        #region Attributes
        private readonly IConnectionManager connectionManager;
        private readonly ISessionManager sessionManager;
        private readonly WorldContext worldContext;
        #endregion

        #region Properties
        #endregion

        public UserConnectHandler(
            IConnectionManager connectionManager,
            ISessionManager sessionManager,
            WorldContext worldContext)
        {
            this.connectionManager = connectionManager;
            this.sessionManager = sessionManager;
            this.worldContext = worldContext;
        }

        #region Methods
        public async Task Handle(
            UserConnectCommand command)
        {
            // Register the the connection (one connection per user only, replaced with old connection)
            connectionManager.Add(command.UserID, command.ConnectionID);

            // Automatic reconnect: the new connection ID is in no group yet, so put it back in the player's room
            var playerInstanceId = sessionManager.Get(command.UserID);
            var roomId = playerInstanceId == null
                ? null
                : worldContext.GetEntity(playerInstanceId)?.GetComponent<TransformInstance>()?.RoomSpatialID;
            if (roomId != null)
                await connectionManager.Group(command.ConnectionID, roomId);
        }
        #endregion
    }
}