using Application.Feature.Abstraction;
using Application.Feature.Party.Command;
using Application.Service.WorldService;

namespace Application.Feature.Party.Handler
{
    public class KickPartyMemberHandler : IHandler<KickPartyMemberCommand>
    {
        #region Attributes
        private readonly PartyService partyService;
        #endregion

        #region Properties
        #endregion

        public KickPartyMemberHandler(
            PartyService partyService)
        {
            this.partyService = partyService;
        }

        #region Methods
        public Task Handle(
            KickPartyMemberCommand command)
        {
            return partyService.KickAsync(command.UserID, command.TargetUserID);
        }
        #endregion
    }
}
