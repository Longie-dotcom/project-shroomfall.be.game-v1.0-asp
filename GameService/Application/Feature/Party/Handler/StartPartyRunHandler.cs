using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Application.Service.WorldService;

namespace Application.Feature.Party.Handler
{
    public class StartPartyRunHandler : IHandler<StartPartyRunCommand>
    {
        #region Attributes
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public StartPartyRunHandler(
            PartyService partyService)
        {
            this.partyService = partyService;
        }

        #region Methods
        public Task Handle(
            StartPartyRunCommand command)
        {
            return partyService.StartAsync(command.UserID);
        }
        #endregion
    }
}
