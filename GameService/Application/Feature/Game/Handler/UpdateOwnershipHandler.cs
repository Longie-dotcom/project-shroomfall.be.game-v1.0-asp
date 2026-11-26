using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using AutoMapper;
using Contract.DTO.Runtime.EntityDomain.Component;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class UpdateOwnershipHandler : IHandler<UpdateOwnershipCommand>
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public UpdateOwnershipHandler(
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
            UpdateOwnershipCommand command)
        {
            var dto = command.DTO;

            // Validate session existence
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (string.IsNullOrWhiteSpace(playerInstanceId))
                throw new Unauthorized(
                    ApplicationCode.GameHandlerCode.UpdateOwnershipSessionNotFound,
                    $"User with user ID: {command.UserID} has no session");

            // Validate player instance existence
            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.UpdateOwnershipPlayerInstanceNotFound,
                    $"User with user ID: {command.UserID} has no player instance");

            // Get ownership
            var ownership = player.GetComponent<OwnershipInstance>();
            if (ownership == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.UpdateOwnershipComponentMissing,
                    $"Player instance {playerInstanceId} is missing OwnershipInstance component");

            // Get transform
            var transform = player.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.UpdateOwnershipTransformMissing,
                    $"Player instance {playerInstanceId} is missing TransformInstance component");

            // Update ownership (validates name, birth date and gender)
            ownership.UpdateOwnership(dto.Name, dto.BirthDate, dto.Gender);

            // Publish changes
            eventBus.Publish(new EntityOwnershipChangedEvent(
                playerInstanceId,
                transform.RoomSpatialID,
                mapper.Map<OwnershipInstanceDTO>(ownership)));

            await Task.CompletedTask;
        }
        #endregion
    }
}
