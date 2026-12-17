using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Contract.DTO.Feature.Game.Response;

namespace Infrastructure.Realtime.Events.Game
{
    public class ItemCooldownStartedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        private readonly ISessionManager sessionManager;
        private readonly IConnectionManager connectionManager;
        #endregion

        #region Properties
        #endregion

        public ItemCooldownStartedHandler(
            IRealtimePublisher publisher,
            ISessionManager sessionManager,
            IConnectionManager connectionManager)
        {
            this.publisher = publisher;
            this.sessionManager = sessionManager;
            this.connectionManager = connectionManager;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not ItemCooldownStartedEvent cooldownEvent)
                return;

            // Only the player who used the item sees its cooldown
            var userId = sessionManager.GetUserIdByPlayerId(cooldownEvent.EntityInstanceID);
            if (userId == null)
                return;

            var connectionId = connectionManager.Get(userId);
            if (connectionId == null)
                return;

            await publisher.SendItemCooldownStarted(
                connectionId,
                new ItemCooldownStartedDTO()
                {
                    ItemInstanceID = cooldownEvent.ItemInstanceID,
                    Duration = cooldownEvent.Duration
                });
        }
        #endregion
    }
}