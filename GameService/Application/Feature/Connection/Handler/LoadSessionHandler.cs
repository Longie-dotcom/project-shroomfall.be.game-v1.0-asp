using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.MetaService;
using Application.Service.WorldService;
using Contract;
using Contract.Enum.MetaDomain.Effect;
using AutoMapper;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Runtime.EntityDomain;
using Contract.DTO.Runtime.WorldDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Connection.Handler
{
    public class LoadSessionHandler : IHandler<LoadSessionCommand, SaveGameDTO>
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly ISessionManager sessionManager;
        private readonly RoomMigrationService roomMigrationService;
        private readonly ResidencyService residencyService;
        private readonly PartyService partyService;
        private readonly VitalService vitalService;
        private readonly TutorialService tutorialService;
        #endregion

        #region Properties
        #endregion

        public LoadSessionHandler(
            IMapper mapper,
            ISessionManager sessionManager,
            RoomMigrationService roomMigrationService,
            ResidencyService residencyService,
            PartyService partyService,
            VitalService vitalService,
            TutorialService tutorialService)
        {
            this.mapper = mapper;
            this.sessionManager = sessionManager;
            this.roomMigrationService = roomMigrationService;
            this.residencyService = residencyService;
            this.partyService = partyService;
            this.vitalService = vitalService;
            this.tutorialService = tutorialService;
        }

        #region Methods
        public async Task<SaveGameDTO> Handle(
            LoadSessionCommand command)
        {
            var dto = command.DTO;

            // Ensure Player is in RAM
            var player = await residencyService.EnsurePlayerExisted(dto.PlayerInstanceID);

            // Validate ownership
            var ownership = player.GetComponent<OwnershipInstance>();
            if (command.UserID != ownership!.UserID)
                throw new Unauthorized(
                    ApplicationCode.ConnectionHandlerCode.LoadSessionUnauthorizedPlayer,
                    $"Player session is unauthorized");

            // First load clears the session's NEW badge
            ownership.MarkLoaded(DateTime.UtcNow);

            // Still in a running party: back into the team room where the entity stayed while offline
            var runRoomId = partyService.GetRunRoom(command.UserID);
            if (runRoomId != null)
            {
                if (player.GetComponent<TransformInstance>()?.RoomSpatialID != runRoomId)
                    throw new BadRequest(
                        ApplicationCode.PartyServiceCode.PlayerAlreadyInRun,
                        $"User {command.UserID} has another character in a run: rejoin with it or leave the party first.");

                var runRoom = await roomMigrationService.RejoinRoomAsync(player);
                sessionManager.Add(command.UserID, player.ID);
                return BuildSaveGame(player, runRoom);
            }

            // Never stay downed outside a team room (e.g. a save made mid-run before a crash)
            if (DeathService.IsDowned(player))
                vitalService.RestoreVitalByRate(player, AttributeType.Health, Constraint.PLAYER_RESPAWN_HEALTH_RATE);

            // Migrate player to their Personal Room, or their own tutorial room while the tutorial runs (Handles spawn points, network groups, etc.)
            var snapshot = await roomMigrationService.EnterRoomAsync(
                player: player,
                destinationRoomId: tutorialService.ResolveRoom(player, ownership));

            // Add session
            sessionManager.Add(command.UserID, player.ID);

            return BuildSaveGame(player, snapshot);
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