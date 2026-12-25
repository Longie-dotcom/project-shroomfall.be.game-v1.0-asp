using Contract.DTO.Feature.Game.Command;

namespace Application.Feature.Game.Command
{
    public class FetchTopPlayersCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public TopPlayerQueryDTO DTO { get; }
        #endregion

        public FetchTopPlayersCommand(
            TopPlayerQueryDTO dto)
        {
            DTO = dto;
        }

        #region Methods
        #endregion
    }
}
