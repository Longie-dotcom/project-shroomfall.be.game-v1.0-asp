using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Application.Service.WorldService;
using Contract.DTO.Feature.Party.Response;

namespace Application.Feature.Party.Handler
{
    public class CreatePartyHandler : IHandler<CreatePartyCommand, PartyDTO>
    {
        #region Attributes
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public CreatePartyHandler(
            PartyService partyService)
        {
            this.partyService = partyService;
        }

        #region Methods
        public Task<PartyDTO> Handle(
            CreatePartyCommand command)
        {
            return partyService.CreateAsync(command.UserID, command.DTO.RunDefinitionID, command.DTO.StartLevel);
        }
        #endregion
    }
}
