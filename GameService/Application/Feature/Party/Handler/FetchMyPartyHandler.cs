using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Application.Service.WorldService;
using Contract.DTO.Feature.Party.Response;

namespace Application.Feature.Party.Handler
{
    public class FetchMyPartyHandler : IHandler<FetchMyPartyCommand, PartyDTO?>
    {
        #region Attributes
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public FetchMyPartyHandler(
            PartyService partyService)
        {
            this.partyService = partyService;
        }

        #region Methods
        public Task<PartyDTO?> Handle(
            FetchMyPartyCommand command)
        {
            return Task.FromResult(partyService.GetMine(command.UserID));
        }
        #endregion
    }
}
