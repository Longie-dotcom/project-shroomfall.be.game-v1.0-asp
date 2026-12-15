using Contract.DTO.Feature.Party.Command;

namespace Application.Feature.Party.Command
{
    public class CreatePartyCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public CreatePartyDTO DTO { get; }
        #endregion

        public CreatePartyCommand(
            string userId,
            CreatePartyDTO dto)
        {
            UserID = userId;
            DTO = dto;
        }

        #region Methods
        #endregion
    }
}
