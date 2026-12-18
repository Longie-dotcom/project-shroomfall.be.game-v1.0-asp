using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using AutoMapper;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Runtime.EntityDomain;
using Domain.DomainException;
using ResponseCode;

namespace Application.Feature.Connection.Handler
{
    public class ResyncSessionHandler : IHandler<ResyncSessionCommand, SaveGameDTO>
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly ISessionManager sessionManager;
        private readonly WorldContext worldContext;
        private readonly RoomMigrationService roomMigrationService;
        #endregion

        #region Properties
        #endregion

        public ResyncSessionHandler(
            IMapper mapper,
            ISessionManager sessionManager,
            WorldContext worldContext,
            RoomMigrationService roomMigrationService)
        {
            this.mapper = mapper;
            this.sessionManager = sessionManager;
            this.worldContext = worldContext;
            this.roomMigrationService = roomMigrationService;
        }

        #region Methods
        public async Task<SaveGameDTO> Handle(
            ResyncSessionCommand command)
        {
            var playerInstanceId = sessionManager.Get(command.UserID);
            var player = playerInstanceId == null ? null : worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new NotFound(
                    ApplicationCode.ConnectionHandlerCode.ResyncSessionNotLoaded,
                    $"User '{command.UserID}' has no loaded player to resync.");

            // Also puts the current connection back in the room's group
            var room = await roomMigrationService.RejoinRoomAsync(player);

            return new SaveGameDTO
            {
                PlayerData = mapper.Map<EntityInstanceDTO>(player),
                RoomData = room
            };
        }
        #endregion
    }
}
