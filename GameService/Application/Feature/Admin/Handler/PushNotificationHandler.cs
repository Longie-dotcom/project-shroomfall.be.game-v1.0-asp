using Application.Feature.Abstraction;
using Application.Feature.Admin.Command;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Utility;
using Contract;
using Contract.DTO.Feature.Admin.Command;
using Domain.DomainException;
using ResponseCode;

namespace Application.Feature.Admin.Handler
{
    public class PushNotificationHandler : IHandler<PushNotificationCommand, NotificationDTO>
    {
        #region Attributes
        private readonly INotificationQueue notificationQueue;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public PushNotificationHandler(
            INotificationQueue notificationQueue,
            IEventBus eventBus)
        {
            this.notificationQueue = notificationQueue;
            this.eventBus = eventBus;
        }

        #region Methods
        public async Task<NotificationDTO> Handle(
            PushNotificationCommand command)
        {
            // Validate message
            var message = command.DTO.Message?.Trim() ?? string.Empty;
            if (message.Length == 0 || message.Length > Constraint.NOTIFICATION_MESSAGE_MAX_LENGTH)
                throw new BadRequest(
                    ApplicationCode.AdminHandlerCode.PushNotificationMessageInvalid,
                    $"Notification from user {command.UserID} rejected. Message must be 1-{Constraint.NOTIFICATION_MESSAGE_MAX_LENGTH} characters. Length: {message.Length}");

            var objective = command.DTO.Objective?.Trim() ?? string.Empty;
            if (objective.Length == 0 || objective.Length > Constraint.NOTIFICATION_OBJECTIVE_MAX_LENGTH)
                throw new BadRequest(
                    ApplicationCode.AdminHandlerCode.PushNotificationObjectiveInvalid,
                    $"Notification from user {command.UserID} rejected. Objective must be 1-{Constraint.NOTIFICATION_OBJECTIVE_MAX_LENGTH} characters. Length: {objective.Length}");

            // Id and time come from the server, never from the client
            var notification = new NotificationDTO
            {
                Id = Guid.NewGuid().ToString(),
                Type = command.DTO.Type,
                Objective = objective,
                Message = message,
                CreatedAt = DateTime.UtcNow
            };

            // Queue before broadcast, so a player fetching right after the event already sees it
            notificationQueue.Enqueue(notification);

            // Publish changes
            eventBus.Publish(new NotificationPushedEvent(notification));

            return await Task.FromResult(notification);
        }
        #endregion
    }
}
