using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using AutoMapper;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Runtime.EntityDomain;
using Contract.Enum.EntityDomain;
using Domain.DomainException;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class FinishTutorialLandHandler : IHandler<FinishTutorialLandCommand, SaveGameDTO>
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly ISessionManager sessionManager;
        private readonly RoomMigrationService roomMigrationService;
        private readonly TutorialService tutorialService;
        #endregion

        #region Properties
        #endregion

        public FinishTutorialLandHandler(
            IMapper mapper,
            ISessionManager sessionManager,
            RoomMigrationService roomMigrationService,
            TutorialService tutorialService)
        {
            this.mapper = mapper;
            this.sessionManager = sessionManager;
            this.roomMigrationService = roomMigrationService;
            this.tutorialService = tutorialService;
        }

        #region Methods
        public async Task<SaveGameDTO> Handle(
            FinishTutorialLandCommand command)
        {
            var (player, ownership) = tutorialService.GetPlayer(sessionManager, command.UserID);

            var transform = tutorialService.GetTransformIn(player, TutorialService.LAND_ROOM_DEFINITION_ID);
            if (ownership.TutorialStep != TutorialStep.DefeatEnemies || transform == null)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.TutorialStepInvalid,
                    $"User {command.UserID} cannot finish the tutorial land on tutorial step {ownership.TutorialStep}");

            if (tutorialService.HasCreatures(transform.RoomSpatialID))
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.TutorialEnemiesRemaining,
                    $"User {command.UserID} still has creatures left in the tutorial land");

            var landRoomId = transform.RoomSpatialID;
            ownership.CompleteTutorialStep(TutorialStep.DefeatEnemies);

            var room = await roomMigrationService.EnterRoomAsync(
                player: player,
                destinationRoomId: tutorialService.ResolveRoom(player, ownership),
                useEntrySpawn: true);

            await tutorialService.DestroyRoomAsync(landRoomId);

            return new SaveGameDTO
            {
                PlayerData = mapper.Map<EntityInstanceDTO>(player),
                RoomData = room
            };
        }
        #endregion
    }
}
