using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Application.Interface.Utility;
using Application.Service.WorldService;
using Contract;
using Contract.DTO.Feature.Game.Command;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class ChatHandler : IHandler<ChatCommand>
    {
        #region Attributes
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly IChatQueue chatQueue;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public ChatHandler(
            WorldContext worldContext,
            ISessionManager sessionManager,
            IChatQueue chatQueue,
            IEventBus eventBus)
        {
            this.worldContext = worldContext;
            this.sessionManager = sessionManager;
            this.chatQueue = chatQueue;
            this.eventBus = eventBus;
        }

        #region Methods
        public async Task Handle(
            ChatCommand command)
        {
            // Validate message
            var message = command.DTO?.Message?.Trim() ?? string.Empty;
            if (message.Length == 0 || message.Length > Constraint.CHAT_MESSAGE_MAX_LENGTH)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.ChatMessageInvalid,
                    $"Chat from user {command.UserID} rejected. Message must be 1-{Constraint.CHAT_MESSAGE_MAX_LENGTH} characters. Length: {message.Length}");

            // Validate session existence
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (string.IsNullOrWhiteSpace(playerInstanceId))
                throw new Unauthorized(
                    ApplicationCode.GameHandlerCode.ChatSessionNotFound,
                    $"User with user ID: {command.UserID} has no session");

            // Validate player instance existence
            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.ChatPlayerInstanceNotFound,
                    $"User with user ID: {command.UserID} has no player instance");

            // Get ownership (sender name)
            var ownership = player.GetComponent<OwnershipInstance>();
            if (ownership == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.ChatOwnershipMissing,
                    $"Player instance {playerInstanceId} is missing OwnershipInstance component");

            // Sender fields come from the server, never from the client
            var chat = new ChatDTO
            {
                PlayerInstanceID = playerInstanceId,
                SenderName = ownership.Name,
                Message = message,
                CreatedAt = DateTime.UtcNow
            };

            if (!chatQueue.TryEnqueue(chat, TimeSpan.FromSeconds(Constraint.CHAT_COOLDOWN_SECONDS)))
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.ChatTooFrequent,
                    $"Chat from player {playerInstanceId} rejected. Wait {Constraint.CHAT_COOLDOWN_SECONDS}s between messages.");

            // Publish changes
            eventBus.Publish(new MessageChattedEvent(chat));

            await Task.CompletedTask;
        }
        #endregion
    }
}
