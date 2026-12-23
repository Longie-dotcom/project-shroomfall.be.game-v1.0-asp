using Application.Interface.Cache;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService.Creation;
using Contract.Enum.EntityDomain;
using Contract.Enum.WorldDomain;
using Domain.Runtime.EntityDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Service.WorldService
{
    public class TutorialService
    {
        #region Attributes
        public const string HOME_ROOM_DEFINITION_ID = "tutorial-home";
        public const string LAND_ROOM_DEFINITION_ID = "tutorial-land";
        private const string ROOM_SPATIAL_PREFIX = "tutorial_";

        private readonly InitializationService initializationService;
        private readonly ResidencyService residencyService;
        private readonly WorldContext worldContext;
        private readonly ICacheProvider cacheProvider;
        #endregion

        #region Properties
        #endregion

        public TutorialService(
            InitializationService initializationService,
            ResidencyService residencyService,
            WorldContext worldContext,
            ICacheProvider cacheProvider)
        {
            this.initializationService = initializationService;
            this.residencyService = residencyService;
            this.worldContext = worldContext;
            this.cacheProvider = cacheProvider;
        }

        #region Methods
        public static string? GetRoomDefinitionId(
            TutorialStep step)
        {
            return step switch
            {
                TutorialStep.Story or TutorialStep.Move or TutorialStep.BoardBoat => HOME_ROOM_DEFINITION_ID,
                TutorialStep.MeetOldMan or TutorialStep.DefeatEnemies => LAND_ROOM_DEFINITION_ID,
                _ => null
            };
        }

        public static bool IsTutorialRoom(
            string? roomSpatialId)
        {
            return roomSpatialId?.StartsWith(ROOM_SPATIAL_PREFIX, StringComparison.Ordinal) == true;
        }

        public string ResolveRoom(
            EntityInstance player,
            OwnershipInstance ownership)
        {
            var roomDefinitionId = GetRoomDefinitionId(ownership.TutorialStep);
            if (roomDefinitionId == null)
                return ownership.PersonalRoomID;

            var roomSpatialId = $"{ROOM_SPATIAL_PREFIX}{roomDefinitionId}_{player.ID}";
            if (worldContext.GetRoom(roomSpatialId) == null)
                initializationService.InitializeRoom(roomDefinitionId, roomSpatialId, RoomLifecyclePolicy.Ephemeral);

            return roomSpatialId;
        }

        // The session's player and its ownership, for the tutorial endpoints
        public (EntityInstance player, OwnershipInstance ownership) GetPlayer(
            ISessionManager sessionManager,
            string userId)
        {
            var playerInstanceId = sessionManager.Get(userId);
            if (playerInstanceId == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.TutorialSessionNotFound,
                    $"Session missing for user ID: {userId}");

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

            return (player, ownership);
        }

        // The player's transform when they stand in a tutorial room of that definition, else null
        public TransformInstance? GetTransformIn(
            EntityInstance player,
            string roomDefinitionId)
        {
            var transform = player.GetComponent<TransformInstance>();
            if (transform == null || !IsTutorialRoom(transform.RoomSpatialID))
                return null;

            return worldContext.GetRoom(transform.RoomSpatialID)?.DefinitionID == roomDefinitionId ? transform : null;
        }

        public bool HasCreatures(
            string roomSpatialId)
        {
            return worldContext.GetEntitiesByRoom(roomSpatialId)
                .Any(e => cacheProvider.Entity.Get(e.DefinitionID)?.Type == EntityType.Creature);
        }

        public bool IsOnExit(
            EntityInstance player,
            string roomDefinitionId)
        {
            var transform = GetTransformIn(player, roomDefinitionId);
            if (transform == null)
                return false;

            var cell = cacheProvider.Room.GetTopCell(
                roomDefinitionId,
                (int)MathF.Floor(transform.Position.X),
                (int)MathF.Floor(transform.Position.Y));
            return cell?.Type == CellType.Exit;
        }

        public Task DestroyRoomAsync(
            string roomSpatialId)
        {
            return IsTutorialRoom(roomSpatialId)
                ? residencyService.DestroyRoom(roomSpatialId)
                : Task.CompletedTask;
        }
        #endregion
    }
}
