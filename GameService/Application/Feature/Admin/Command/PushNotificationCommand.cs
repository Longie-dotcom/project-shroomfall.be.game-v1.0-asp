using Contract.DTO.Feature.Admin.Command;

namespace Application.Feature.Admin.Command
{
    public class PushNotificationCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public NotificationDTO DTO { get; }
        #endregion

        public PushNotificationCommand(
            string userId,
            NotificationDTO dto)
        {
            UserID = userId;
            DTO = dto;
        }

        #region Methods
        #endregion
    }
}
