using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;

namespace Infrastructure.Realtime.Events.Game
{
    public class NotificationPushedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        #endregion

        #region Properties
        #endregion

        public NotificationPushedHandler(
            IRealtimePublisher publisher)
        {
            this.publisher = publisher;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not NotificationPushedEvent pushed)
                return;

            await publisher.SendNotificationPushed(pushed.Notification);
        }
        #endregion
    }
}
