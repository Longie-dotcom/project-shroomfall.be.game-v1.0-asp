using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using AutoMapper;
using Contract.DTO.Feature.Game.Response;
using Contract.DTO.Runtime.MetaDomain;

namespace Infrastructure.Realtime.Events.Game
{
    public class InventoryItemChangedHandler : IEventHandler
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly IRealtimePublisher publisher;
        private readonly ISessionManager sessionManager;
        private readonly IConnectionManager connectionManager;
        #endregion

        #region Properties
        #endregion

        public InventoryItemChangedHandler(
            IMapper mapper,
            IRealtimePublisher publisher,
            ISessionManager sessionManager,
            IConnectionManager connectionManager)
        {
            this.mapper = mapper;
            this.publisher = publisher;
            this.sessionManager = sessionManager;
            this.connectionManager = connectionManager;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not InventoryItemChangedEvent changedEvent)
                return;

            var userId = sessionManager.GetUserIdByPlayerId(changedEvent.EntityInstanceID);
            if (userId == null)
                return;

            var connectionId = connectionManager.Get(userId);
            if (connectionId == null)
                return;

            var item = mapper.Map<ItemInstanceDTO>(changedEvent.ItemInstance);

            await publisher.SendInventoryItemChanged(
                connectionId,
                new InventoryItemChangedDTO()
                {
                    Item = item,
                    EventType = changedEvent.ChangeType
                });
        }
        #endregion
    }
}