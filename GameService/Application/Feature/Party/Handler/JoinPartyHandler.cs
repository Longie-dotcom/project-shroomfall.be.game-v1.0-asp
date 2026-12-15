using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Application.Service.WorldService;
using Contract.DTO.Feature.Party.Response;

namespace Application.Feature.Party.Handler
{
    public class JoinPartyHandler : IHandler<JoinPartyCommand, PartyDTO>
    {
        #region Attributes
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public JoinPartyHandler(
            PartyService partyService)
        {
            this.partyService = partyService;
        }

        #region Methods
        public Task<PartyDTO> Handle(
            JoinPartyCommand command)
        {
            return partyService.JoinAsync(command.UserID, command.Code);
        }
        #endregion
    }
}
