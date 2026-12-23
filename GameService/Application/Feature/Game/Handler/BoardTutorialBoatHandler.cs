using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using AutoMapper;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Runtime.EntityDomain;
using Contract.Enum.EntityDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class BoardTutorialBoatHandler : IHandler<BoardTutorialBoatCommand, SaveGameDTO>
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly ISessionManager sessionManager;
        private readonly WorldContext worldContext;
        private readonly RoomMigrationService roomMigrationService;
        private readonly TutorialService tutorialService;
        #endregion

        #region Properties
        #endregion

        public BoardTutorialBoatHandler(
            IMapper mapper,
            ISessionManager sessionManager,
            WorldContext worldContext,
            RoomMigrationService roomMigrationService,
            TutorialService tutorialService)
        {
            this.mapper = mapper;
            this.sessionManager = sessionManager;
            this.worldContext = worldContext;
            this.roomMigrationService = roomMigrationService;
            this.tutorialService = tutorialService;
        }

        #region Methods
        public async Task<SaveGameDTO> Handle(
            BoardTutorialBoatCommand command)
        {
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (playerInstanceId == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.TutorialSessionNotFound,
                    $"Session missing for user ID: {command.UserID}");

            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.TutorialPlayerInstanceNotFound,
                    $"Player runtime instance missing for ID: {playerInstanceId}");

            var ownership = player.GetComponent<OwnershipInstance>();
            if (ownership == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.TutorialOwnershipMissing,
                    $"Player {playerInstanceId} has no OwnershipInstance");

            if (ownership.TutorialStep != TutorialStep.BoardBoat)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.TutorialStepInvalid,
                    $"User {command.UserID} cannot board the boat while on tutorial step {ownership.TutorialStep}");

            if (!tutorialService.IsOnExit(player, TutorialService.HOME_ROOM_DEFINITION_ID))
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.TutorialNotOnBoat,
                    $"User {command.UserID} is not standing on the boat");

            var homeRoomId = player.GetComponent<TransformInstance>()!.RoomSpatialID;
            ownership.CompleteTutorialStep(TutorialStep.BoardBoat);

            // Entry spawn: arriving from the home room puts the player at the dock
            var room = await roomMigrationService.EnterRoomAsync(
                player: player,
                destinationRoomId: tutorialService.ResolveRoom(player, ownership),
                useEntrySpawn: true);

            await tutorialService.DestroyRoomAsync(homeRoomId);

            return new SaveGameDTO
            {
                PlayerData = mapper.Map<EntityInstanceDTO>(player),
                RoomData = room
            };
        }
        #endregion
    }
}
