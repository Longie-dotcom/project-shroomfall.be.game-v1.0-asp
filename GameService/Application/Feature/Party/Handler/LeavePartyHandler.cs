using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Application.Service.WorldService;

namespace Application.Feature.Party.Handler
{
    public class LeavePartyHandler : IHandler<LeavePartyCommand>
    {
        #region Attributes
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public LeavePartyHandler(
            PartyService partyService)
        {
            this.partyService = partyService;
        }

        #region Methods
        public Task Handle(
            LeavePartyCommand command)
        {
            return partyService.LeaveAsync(command.UserID);
        }
        #endregion
    }
}
