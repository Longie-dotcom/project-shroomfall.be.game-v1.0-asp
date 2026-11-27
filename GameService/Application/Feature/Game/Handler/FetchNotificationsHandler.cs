using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Utility;
using Contract.DTO.Feature.Admin.Command;

namespace Application.Feature.Game.Handler
{
    public class FetchNotificationsHandler : IHandler<FetchNotificationsCommand, List<NotificationDTO>>
    {
        #region Attributes
        private readonly INotificationQueue notificationQueue;
        #endregion

        #region Properties
        #endregion

        public FetchNotificationsHandler(
            INotificationQueue notificationQueue)
        {
            this.notificationQueue = notificationQueue;
        }

        #region Methods
        public Task<List<NotificationDTO>> Handle(
            FetchNotificationsCommand command)
        {
            return Task.FromResult(notificationQueue.GetAll());
        }
        #endregion
    }
}
