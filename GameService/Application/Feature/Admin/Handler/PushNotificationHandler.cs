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
            // Validate every locale entry
            var message = Normalize(command.DTO.Message, Constraint.NOTIFICATION_MESSAGE_MAX_LENGTH)
                ?? throw new BadRequest(
                    ApplicationCode.AdminHandlerCode.PushNotificationMessageInvalid,
                    $"Notification from user {command.UserID} rejected. Message needs at least one locale, unique non-empty keys, and values of 1-{Constraint.NOTIFICATION_MESSAGE_MAX_LENGTH} characters.");

            var objective = Normalize(command.DTO.Objective, Constraint.NOTIFICATION_OBJECTIVE_MAX_LENGTH)
                ?? throw new BadRequest(
                    ApplicationCode.AdminHandlerCode.PushNotificationObjectiveInvalid,
                    $"Notification from user {command.UserID} rejected. Objective needs at least one locale, unique non-empty keys, and values of 1-{Constraint.NOTIFICATION_OBJECTIVE_MAX_LENGTH} characters.");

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

        // Trimmed copy of the locale text, or null when it is empty, has a blank or duplicate key, or a value out of range
        private static LocaleNotificationDTO? Normalize(
            LocaleNotificationDTO? locale,
            int maxLength)
        {
            var entries = (locale?.Entries ?? new List<LocaleNotificationEntryDTO>())
                .Select(x => new LocaleNotificationEntryDTO
                {
                    Key = x?.Key?.Trim() ?? string.Empty,
                    Value = x?.Value?.Trim() ?? string.Empty
                })
                .ToList();

            var isValid = entries.Count > 0
                && entries.All(x => x.Key.Length > 0 && x.Value.Length > 0 && x.Value.Length <= maxLength)
                && entries.Select(x => x.Key).Distinct().Count() == entries.Count;

            return isValid ? new LocaleNotificationDTO { Entries = entries } : null;
        }
        #endregion
    }
}
