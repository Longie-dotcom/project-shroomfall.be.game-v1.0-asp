using Application.Interface.Utility;
using Contract;
using Contract.DTO.Feature.Admin.Command;

namespace Infrastructure.Utility
{
    public class NotificationQueue : INotificationQueue
    {
        #region Attributes
        private readonly Queue<NotificationDTO> queue = new();
        private readonly object gate = new();
        #endregion

        #region Properties
        #endregion

        public NotificationQueue() { }

        #region Methods
        public void Enqueue(
            NotificationDTO notification)
        {
            lock (gate)
            {
                queue.Enqueue(notification);
                while (queue.Count > Constraint.NOTIFICATION_HISTORY_LIMIT)
                    queue.Dequeue();
            }
        }

        public List<NotificationDTO> GetAll()
        {
            lock (gate)
            {
                return queue.ToList();
            }
        }
        #endregion
    }
}
