using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Utility;
using Contract.DTO.Feature.Game.Command;

namespace Application.Feature.Game.Handler
{
    public class FetchChatsHandler : IHandler<FetchChatsCommand, List<ChatDTO>>
    {
        #region Attributes
        private readonly IChatQueue chatQueue;
        #endregion

        #region Properties
        #endregion

        public FetchChatsHandler(
            IChatQueue chatQueue)
        {
            this.chatQueue = chatQueue;
        }

        #region Methods
        public Task<List<ChatDTO>> Handle(
            FetchChatsCommand command)
        {
            return Task.FromResult(chatQueue.GetAll());
        }
        #endregion
    }
}
