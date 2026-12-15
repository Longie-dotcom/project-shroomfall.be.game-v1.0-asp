using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;

namespace Infrastructure.Realtime.Events.Game
{
    public class PartyUpdatedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        private readonly IConnectionManager connectionManager;
        #endregion

        #region Properties
        #endregion

        public PartyUpdatedHandler(
            IRealtimePublisher publisher,
            IConnectionManager connectionManager)
        {
            this.publisher = publisher;
            this.connectionManager = connectionManager;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not PartyUpdatedEvent updated)
                return;

            foreach (var userId in updated.UserIDs)
            {
                var connectionId = connectionManager.Get(userId);
                if (connectionId != null)
                    await publisher.SendPartyUpdated(connectionId, updated.Party);
            }
        }
        #endregion
    }
}
