using Contract.DTO.Feature.Game.Command;

namespace Application.Feature.Game.Command
{
    public class UpdateOwnershipCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public UpdatePlayerOwnershipDTO DTO { get; }
        #endregion

        public UpdateOwnershipCommand(
            string userId,
            UpdatePlayerOwnershipDTO dto)
        {
            UserID = userId;
            DTO = dto;
        }

        #region Methods
        #endregion
    }
}
