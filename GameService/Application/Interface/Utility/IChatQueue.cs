using Contract.DTO.Feature.Game.Command;

namespace Application.Interface.Utility
{
    public interface IChatQueue
    {
        // Adds the message unless the same player sent one within the cooldown; false = rejected
        bool TryEnqueue(
            ChatDTO chat,
            TimeSpan cooldown);

        // Oldest first
        List<ChatDTO> GetAll();
    }
}
