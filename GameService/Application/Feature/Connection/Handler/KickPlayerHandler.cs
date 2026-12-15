using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Realtime;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;

namespace Application.Feature.Connection.Handler
{
    public class KickPlayerHandler : IHandler<KickPlayerCommand>
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        private readonly IConnectionManager connectionManager;
        private readonly IHandler<UnloadSessionCommand> unloadSessionHandler;
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public KickPlayerHandler(
            IRealtimePublisher publisher,
            IConnectionManager connectionManager,
            IHandler<UnloadSessionCommand> unloadSessionHandler,
            PartyService partyService)
        {
            this.publisher = publisher;
            this.connectionManager = connectionManager;
            this.unloadSessionHandler = unloadSessionHandler;
            this.partyService = partyService;
        }

        #region Methods
        public async Task Handle(
            KickPlayerCommand command)
        {
            if (string.IsNullOrWhiteSpace(command.UserID))
                return;

            // Announce before unloading, while the client is still listening (offline players get no message)
            var connectionId = connectionManager.Get(command.UserID);
            if (connectionId != null)
                await publisher.SendPlayerBanned(connectionId, command.Reason);

            await partyService.LeaveAsync(command.UserID);

            // No-op when the player has no loaded session
            await unloadSessionHandler.Handle(new UnloadSessionCommand(command.UserID));
        }
        #endregion
    }
}
