using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Contract.DTO.Feature.Game.Response;

namespace Infrastructure.Realtime.Events.Game
{
    public class EntityOwnershipChangedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        #endregion

        #region Properties
        #endregion

        public EntityOwnershipChangedHandler(
            IRealtimePublisher publisher)
        {
            this.publisher = publisher;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not EntityOwnershipChangedEvent changed)
                return;

            await publisher.SendEntityOwnershipChanged(
                changed.RoomSpatialID,
                new EntityOwnershipChangedDTO()
                {
                    EntityInstanceID = changed.EntityInstanceID,
                    Ownership = changed.Ownership,
                });
        }
        #endregion
    }
}
