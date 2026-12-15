using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Contract.DTO.Feature.Party.Response;

namespace Infrastructure.Realtime.Events.Game
{
    public class ExperienceChangedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        private readonly ISessionManager sessionManager;
        private readonly IConnectionManager connectionManager;
        #endregion

        #region Properties
        #endregion

        public ExperienceChangedHandler(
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
            if (@event is not ExperienceChangedEvent changed)
                return;

            var userId = sessionManager.GetUserIdByPlayerId(changed.EntityInstanceID);
            var connectionId = userId == null ? null : connectionManager.Get(userId);
            if (connectionId == null)
                return;

            await publisher.SendExperienceChanged(
                connectionId,
                new ExperienceChangedDTO
                {
                    EntityInstanceID = changed.EntityInstanceID,
                    Experience = changed.Experience,
                    Level = changed.Level,
                    LeveledUp = changed.LeveledUp
                });
        }
        #endregion
    }
}
