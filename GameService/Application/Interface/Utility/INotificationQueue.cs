using Contract.DTO.Feature.Admin.Command;

namespace Application.Interface.Utility
{
    public interface INotificationQueue
    {
        // Drops the oldest notification once the history limit is reached
        void Enqueue(
            NotificationDTO notification);

        // Oldest first
        List<NotificationDTO> GetAll();
    }
}
