using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Service.WorldService;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class GetPlayerOwnerHandler : IHandler<GetPlayerOwnerCommand, string?>
    {
        #region Attributes
        private readonly WorldContext worldContext;
        #endregion

        #region Properties
        #endregion

        public GetPlayerOwnerHandler(
            WorldContext worldContext)
        {
            this.worldContext = worldContext;
        }

        #region Methods
        public Task<string?> Handle(
            GetPlayerOwnerCommand command)
        {
            if (string.IsNullOrWhiteSpace(command.PlayerInstanceID))
                throw new BadRequest(
                    ApplicationCode.ReportHandlerCode.PlayerInstanceIdMissing,
                    "Player owner lookup rejected. Player instance ID cannot be null or empty.");

            // Null when the instance is not loaded (player offline) or has no owner (not a player)
            var userId = worldContext
                .GetEntity(command.PlayerInstanceID)?
                .GetComponent<OwnershipInstance>()?
                .UserID;

            return Task.FromResult(userId);
        }
        #endregion
    }
}
