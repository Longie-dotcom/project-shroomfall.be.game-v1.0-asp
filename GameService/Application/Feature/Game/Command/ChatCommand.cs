using Contract.DTO.Feature.Game.Command;

namespace Application.Feature.Game.Command
{
    public class ChatCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public ChatDTO DTO { get; }
        #endregion

        public ChatCommand(
            string userId,
            ChatDTO dto)
        {
            UserID = userId;
            DTO = dto;
        }

        #region Methods
        #endregion
    }
}
