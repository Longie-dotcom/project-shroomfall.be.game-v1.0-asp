using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Cache;
using Application.Interface.Repository;
using Application.Interface.Repository.Base;
using Application.Service.WorldService;
using Application.Service.WorldService.Creation;
using Contract;
using Contract.Common;
using Contract.DTO.Feature.Game.Command;
using Contract.Enum.EntityDomain;
using Contract.Enum.WorldDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using Domain.Snapshot.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Connection.Handler
{
    public class CreateSessionHandler : IHandler<CreateSessionCommand>
    {
        #region Attributes
        private readonly InitializationService initializationService;
        private readonly ICacheProvider cacheProvider;
        private readonly IUnitOfWork nonRelational;
        private readonly WorldContext worldContext;
        #endregion

        #region Properties
        #endregion

        public CreateSessionHandler(
            InitializationService initializationService,
            ICacheProvider cacheProvider,
            IUnitOfWork nonRelational,
            WorldContext worldContext)
        {
            this.initializationService = initializationService;
            this.cacheProvider = cacheProvider;
            this.nonRelational = nonRelational;
            this.worldContext = worldContext;
        }

        #region Methods
        public async Task Handle(
            CreateSessionCommand command)
        {
            var dto = command.DTO;
            ValidateStartRoom(dto.RoomDefinitionID);
            ValidateAppearance(dto.Appearance);

            // Only an account's first adventure plays the tutorial
            bool playsTutorial = !await HasFinishedTutorial(command.UserID);

            initializationService.InitializeRoom(
                roomDefinitionId: dto.RoomDefinitionID,
                roomSpatialId: $"PLAYER_ROOM_{command.UserID}_{Guid.NewGuid():N}",
                userId: command.UserID,
                lifecyclePolicy: RoomLifecyclePolicy.Persistent,
                configurePlayer: player =>
                {
                    // Throws on a bad name before anything is registered or saved
                    player.GetComponent<OwnershipInstance>()?.InitializeNew(dto.PlayerName, DateTime.UtcNow, playsTutorial);

                    var appearance = player.GetComponent<AppearanceInstance>();
                    if (appearance == null)
                        return;

                    var a = dto.Appearance;
                    appearance.UpdateSkinColor(new HSV(a.SkinColor.H, a.SkinColor.S, a.SkinColor.V));
                    appearance.UpdateLayers(a.HairID?.Trim(), a.ShirtID?.Trim(), a.PantID?.Trim(), a.ShoeID?.Trim(), a.AccessoryID?.Trim());
                });
        }

        // Sessions saved before the tutorial existed count as finished, so existing players skip it
        public async Task<bool> HasFinishedTutorial(
            string userId)
        {
            var snapshots = await nonRelational.GetRepository<IEntitySnapshotRepository>().GetPlayerSnapshotByUserIdAsync(userId);

            return snapshots.Any(snapshot =>
            {
                // A session in RAM may be ahead of its last save
                var step = worldContext.GetEntity(snapshot.ID)?.GetComponent<OwnershipInstance>()?.TutorialStep
                    ?? snapshot.GetComponent<OwnershipSnapshot>()?.TutorialStep
                    ?? TutorialStep.Done;

                return step == TutorialStep.Done;
            });
        }

        // Only personal rooms that spawn a new player can start a session; the room decides the class
        private void ValidateStartRoom(
            string roomDefinitionId)
        {
            var room = string.IsNullOrWhiteSpace(roomDefinitionId) ? null : cacheProvider.Room.Get(roomDefinitionId);
            bool spawnsPlayer = room != null && cacheProvider.Room.GetSpawnRules(roomDefinitionId)
                .Any(r => r.Type == SpawnRuleType.Player && r.FromRoomDefinitionID == null);

            if (room == null || room.Type != RoomType.PersonalSpace || !spawnsPlayer)
                throw new BadRequest(
                    ApplicationCode.ConnectionHandlerCode.CreateSessionRoomInvalid,
                    $"Room '{roomDefinitionId}' is not a start room");
        }

        private static void ValidateAppearance(
            UpdatePlayerAppearanceDTO? appearance)
        {
            if (appearance == null || appearance.SkinColor == null)
                throw new BadRequest(
                    ApplicationCode.ConnectionHandlerCode.CreateSessionAppearanceInvalid,
                    "Appearance is required");

            // Layer ids come from the client catalog, so only their size is checked (same rule as updating appearance)
            var layers = new[] { appearance.HairID, appearance.ShirtID, appearance.PantID, appearance.ShoeID, appearance.AccessoryID };
            if (layers.Any(id => id != null && id.Length > Constraint.MAX_APPEARANCE_LAYER_ID_LENGTH))
                throw new BadRequest(
                    ApplicationCode.ConnectionHandlerCode.CreateSessionAppearanceInvalid,
                    $"Appearance layer ids must be at most {Constraint.MAX_APPEARANCE_LAYER_ID_LENGTH} characters");

            var color = appearance.SkinColor;
            if (new[] { color.H, color.S, color.V }.Any(c => !float.IsFinite(c) || c < 0f || c > 1f))
                throw new BadRequest(
                    ApplicationCode.ConnectionHandlerCode.CreateSessionAppearanceInvalid,
                    "Skin color values must be between 0 and 1");
        }
        #endregion
    }
}