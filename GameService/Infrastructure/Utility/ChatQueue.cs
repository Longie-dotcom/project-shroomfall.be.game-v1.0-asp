using Application.Interface.Utility;
using Contract;
using Contract.DTO.Feature.Game.Command;

namespace Infrastructure.Utility
{
    public class ChatQueue : IChatQueue
    {
        #region Attributes
        private readonly Queue<ChatDTO> queue = new();
        private readonly object gate = new();
        #endregion

        #region Properties
        #endregion

        public ChatQueue() { }

        #region Methods
        public bool TryEnqueue(
            ChatDTO chat,
            TimeSpan cooldown)
        {
            lock (gate)
            {
                // Cooldown check and add happen under one lock, so two fast sends can't both pass
                var last = queue.LastOrDefault(x => x.PlayerInstanceID == chat.PlayerInstanceID);
                if (last != null && chat.CreatedAt - last.CreatedAt < cooldown)
                    return false;

                queue.Enqueue(chat);
                while (queue.Count > Constraint.CHAT_HISTORY_LIMIT)
                    queue.Dequeue();

                return true;
            }
        }

        public List<ChatDTO> GetAll()
        {
            lock (gate)
            {
                return queue.ToList();
            }
        }
        #endregion
    }
}
