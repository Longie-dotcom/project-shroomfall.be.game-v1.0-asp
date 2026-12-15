using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Cache;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using AutoMapper;
using Contract;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Runtime.EntityDomain;
using Contract.DTO.Runtime.WorldDomain;
using Contract.Enum.WorldDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class EnterHubHandler : IHandler<EnterHubCommand, SaveGameDTO>
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly ISessionManager sessionManager;
        private readonly WorldContext worldContext;
        private readonly RoomMigrationService roomMigrationService;
        private readonly PartyService partyService;
        private readonly ICacheProvider cacheProvider;
        #endregion

        #region Properties
        #endregion

        public EnterHubHandler(
            IMapper mapper,
            ISessionManager sessionManager,
            WorldContext worldContext,
            RoomMigrationService roomMigrationService,
            PartyService partyService,
            ICacheProvider cacheProvider)
        {
            this.mapper = mapper;
            this.sessionManager = sessionManager;
            this.worldContext = worldContext;
            this.roomMigrationService = roomMigrationService;
            this.partyService = partyService;
            this.cacheProvider = cacheProvider;
        }

        #region Methods
        public async Task<SaveGameDTO> Handle(
            EnterHubCommand command)
        {
            // Validate hub id: hubs are public room definitions whose spatial ID equals the definition ID
            if (cacheProvider.Room.Get(command.HubRoomSpatialID)?.Type != RoomType.PublicSpace)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.EnterHubInvalidHubRoom,
                    $"Hub room '{command.HubRoomSpatialID}' is not a public room definition.");

            // Validate player session existence
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (playerInstanceId == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.EnterHubSessionNotFound,
                    $"Session missing for user ID: {command.UserID}");

            // Validate player runtime existence
            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.EnterHubPlayerInstanceNotFound,
                    $"Player runtime instance missing for ID: {playerInstanceId}");

            // Leaving a team room mid-run leaves the run and the party for good (the party moves and saves the player)
            var runExit = await partyService.LeaveRunAsync(command.UserID, command.HubRoomSpatialID, useEntrySpawn: true);
            if (runExit != null)
                return BuildSaveGame(player, runExit);

            // Migrate player safely using calculated blueprint rules
            var roomInstance = await roomMigrationService.EnterRoomAsync(
                player: player,
                destinationRoomId: command.HubRoomSpatialID,
                useEntrySpawn: true);

            return BuildSaveGame(player, roomInstance);
        }

        private SaveGameDTO BuildSaveGame(
            EntityInstance player,
            RoomInstanceDTO room)
        {
            var saveGame = new SaveGameDTO()
            {
                PlayerData = mapper.Map<EntityInstanceDTO>(player),
                RoomData = room
            };

            return saveGame;
        }
        #endregion
    }
}