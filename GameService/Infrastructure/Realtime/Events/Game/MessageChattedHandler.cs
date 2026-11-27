using Application.Interface.Realtime;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;

namespace Infrastructure.Realtime.Events.Game
{
    public class MessageChattedHandler : IEventHandler
    {
        #region Attributes
        private readonly IRealtimePublisher publisher;
        #endregion

        #region Properties
        #endregion

        public MessageChattedHandler(
            IRealtimePublisher publisher)
        {
            this.publisher = publisher;
        }

        #region Methods
        public async Task Handle(
            IEvent @event)
        {
            if (@event is not MessageChattedEvent chatted)
                return;

            await publisher.SendMessageChatted(chatted.Chat);
        }
        #endregion
    }
}
