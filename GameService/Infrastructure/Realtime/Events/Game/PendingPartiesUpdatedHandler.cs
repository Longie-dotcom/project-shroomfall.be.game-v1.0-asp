using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;

namespace Infrastructure.Realtime.Events.Game
{
    public class PendingPartiesUpdatedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        #endregion

        #region Properties
        #endregion

        public PendingPartiesUpdatedHandler(
            IRealtimePublisher publisher)
        {
            this.publisher = publisher;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not PendingPartiesUpdatedEvent updated)
                return;

            await publisher.SendPendingPartiesUpdated(updated.Parties);
        }
        #endregion
    }
}
