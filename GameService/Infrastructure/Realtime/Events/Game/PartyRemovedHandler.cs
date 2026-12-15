using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Contract.DTO.Feature.Party.Response;

namespace Infrastructure.Realtime.Events.Game
{
    public class PartyRemovedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        private readonly IConnectionManager connectionManager;
        #endregion

        #region Properties
        #endregion

        public PartyRemovedHandler(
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
            if (@event is not PartyRemovedEvent removed)
                return;

            var connectionId = connectionManager.Get(removed.UserID);
            if (connectionId == null)
                return;

            await publisher.SendPartyRemoved(
                connectionId,
                new PartyRemovedDTO
                {
                    Code = removed.Code,
                    Reason = removed.Reason
                });
        }
        #endregion
    }
}
