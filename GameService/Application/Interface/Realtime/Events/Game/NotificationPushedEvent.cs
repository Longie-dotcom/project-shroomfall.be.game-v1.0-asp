using Application.Interface.Realtime.Events;
using Contract.DTO.Feature.Admin.Command;

namespace Application.Interface.Realtime.Events.Game
{
    public class NotificationPushedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public NotificationDTO Notification { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public NotificationPushedEvent(
            NotificationDTO notification)
        {
            Notification = notification;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
