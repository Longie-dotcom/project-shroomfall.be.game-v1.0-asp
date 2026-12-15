using Contract.DTO.Feature.Game.Command;

namespace Application.Feature.Game.Command
{
    public class UpgradeItemCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public UpgradeItemDTO DTO { get; }
        #endregion

        public UpgradeItemCommand(
            string userId,
            UpgradeItemDTO dto)
        {
            UserID = userId;
            DTO = dto;
        }

        #region Methods
        #endregion
    }
}