using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Managers;
using Application.Interface.Realtime.Events.Game;
using Application.Service.WorldService;
using AutoMapper;
using Contract;
using Contract.Common;
using Contract.DTO.Runtime.EntityDomain.Component;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class UpdateAppearanceHandler : IHandler<UpdateAppearanceCommand>
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public UpdateAppearanceHandler(
            IMapper mapper,
            WorldContext worldContext,
            ISessionManager sessionManager,
            IEventBus eventBus)
        {
            this.mapper = mapper;
            this.worldContext = worldContext;
            this.sessionManager = sessionManager;  
            this.eventBus = eventBus;
        }

        #region Methods
        public async Task Handle(
            UpdateAppearanceCommand command)
        {
            var dto = command.DTO;

            // Validate layer ids (they come from the client catalog, so only the size is checked)
            var layers = new[] { dto.HairID, dto.ShirtID, dto.PantID, dto.ShoeID, dto.AccessoryID };
            if (layers.Any(id => id != null && id.Length > Constraint.MAX_APPEARANCE_LAYER_ID_LENGTH))
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.UpdateAppearanceLayerInvalid,
                    $"Appearance layer ids must be at most {Constraint.MAX_APPEARANCE_LAYER_ID_LENGTH} characters");

            // Validate session existence
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (string.IsNullOrWhiteSpace(playerInstanceId))
                throw new Unauthorized(
                    ApplicationCode.GameHandlerCode.UpdateAppearanceSessionNotFound,
                    $"User with user ID: {command.UserID} has no session");

            // Validate player instance existence
            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.UpdateAppearancePlayerInstanceNotFound,
                    $"User with user ID: {command.UserID} has no player instance");

            // Get appearance
            var appearance = player.GetComponent<AppearanceInstance>();
            if (appearance == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.UpdateAppearanceComponentMissing,
                    $"Player instance {playerInstanceId} is missing AppearanceInstance component");

            // Get transform
            var transform = player.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.UpdateAppearanceTransformMissing,
                    $"Player instance {playerInstanceId} is missing TransformInstance component");

            // Update appearance
            appearance.UpdateSkinColor(
                new HSV(dto.SkinColor.H, dto.SkinColor.S, dto.SkinColor.V));
            appearance.UpdateLayers(
                dto.HairID?.Trim(),
                dto.ShirtID?.Trim(),
                dto.PantID?.Trim(),
                dto.ShoeID?.Trim(),
                dto.AccessoryID?.Trim());

            // Publish changes
            eventBus.Publish(new EntityAppearanceChangedEvent(
                playerInstanceId,
                transform.RoomSpatialID,
                mapper.Map<AppearanceInstanceDTO>(appearance)));

            await Task.CompletedTask;
        }
        #endregion
    }
}