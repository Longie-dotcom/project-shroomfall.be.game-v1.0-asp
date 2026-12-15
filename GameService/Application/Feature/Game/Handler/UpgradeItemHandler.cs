using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.MetaService;
using Application.Service.WorldService;
using Domain.DomainException;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class UpgradeItemHandler : IHandler<UpgradeItemCommand>
    {
        #region Attributes
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly ItemService itemService;
        #endregion

        #region Properties
        #endregion

        public UpgradeItemHandler(
            WorldContext worldContext,
            ISessionManager sessionManager,
            ItemService itemService)
        {
            this.worldContext = worldContext;
            this.sessionManager = sessionManager;
            this.itemService = itemService;
        }

        #region Methods
        public Task Handle(
            UpgradeItemCommand command)
        {
            var dto = command.DTO;

            // Validate session existence
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (string.IsNullOrWhiteSpace(playerInstanceId))
                throw new Unauthorized(
                    ApplicationCode.GameHandlerCode.UpgradeItemSessionNotFound,
                    $"User with user ID: {command.UserID} has no session");

            // Validate player instance existence
            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.UpgradeItemPlayerInstanceNotFound,
                    $"User with user ID: {command.UserID} has no player instance");

            itemService.Upgrade(player, dto.ItemInstanceID);

            return Task.CompletedTask;
        }
        #endregion
    }
}
