using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Application.Service.WorldService;
using Contract.DTO.Feature.Party.Response;

namespace Application.Feature.Party.Handler
{
    public class FetchPartiesHandler : IHandler<FetchPartiesCommand, List<PartyDTO>>
    {
        #region Attributes
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public FetchPartiesHandler(
            PartyService partyService)
        {
            this.partyService = partyService;
        }

        #region Methods
        public Task<List<PartyDTO>> Handle(
            FetchPartiesCommand command)
        {
            return Task.FromResult(partyService.GetPending());
        }
        #endregion
    }
}
