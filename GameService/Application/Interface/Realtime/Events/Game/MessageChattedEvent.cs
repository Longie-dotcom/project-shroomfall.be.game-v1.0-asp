using Application.Interface.Realtime.Events;
using Contract.DTO.Feature.Game.Command;

namespace Application.Interface.Realtime.Events.Game
{
    public class MessageChattedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public ChatDTO Chat { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public MessageChattedEvent(
            ChatDTO chat)
        {
            Chat = chat;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
