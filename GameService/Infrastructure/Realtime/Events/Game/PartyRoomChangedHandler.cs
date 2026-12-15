using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using AutoMapper;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Runtime.EntityDomain;

namespace Infrastructure.Realtime.Events.Game
{
    public class PartyRoomChangedHandler : IEventHandler
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly IRealtimePublisher publisher;
        private readonly IConnectionManager connectionManager;
        private readonly WorldContext worldContext;
        #endregion

        #region Properties
        #endregion

        public PartyRoomChangedHandler(
            IMapper mapper,
            IRealtimePublisher publisher,
            IConnectionManager connectionManager,
            WorldContext worldContext)
        {
            this.mapper = mapper;
            this.publisher = publisher;
            this.connectionManager = connectionManager;
            this.worldContext = worldContext;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not PartyRoomChangedEvent changed)
                return;

            var connectionId = connectionManager.Get(changed.UserID);
            if (connectionId == null)
                return;

            // Unloaded before the bus drained (e.g. went offline and was sent home): nothing to show
            var player = worldContext.GetEntity(changed.EntityInstanceID);
            if (player == null)
                return;

            await publisher.SendPartyRoomChanged(
                connectionId,
                new SaveGameDTO
                {
                    PlayerData = mapper.Map<EntityInstanceDTO>(player),
                    RoomData = changed.Room
                });
        }
        #endregion
    }
}
