using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Cache;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using Application.Service.WorldService.Creation;
using Contract.Enum.EntityDomain;
using Contract.Enum.MetaDomain.Item;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.MetaDomain;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class DestroyWorldObjectHandler : IHandler<DestroyWorldObjectCommand>
    {
        #region Attributes
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly ICacheProvider cacheProvider;
        private readonly EntitySpawnService entitySpawnService;
        #endregion

        #region Properties
        #endregion

        public DestroyWorldObjectHandler(
            WorldContext worldContext,
            ISessionManager sessionManager,
            ICacheProvider cacheProvider,
            EntitySpawnService entitySpawnService)
        {
            this.worldContext = worldContext;
            this.sessionManager = sessionManager;
            this.cacheProvider = cacheProvider;
            this.entitySpawnService = entitySpawnService;
        }

        #region Methods
        public Task Handle(
            DestroyWorldObjectCommand command)
        {
            // Validate session existence
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (string.IsNullOrWhiteSpace(playerInstanceId))
                throw new Unauthorized(
                    ApplicationCode.GameHandlerCode.DestroyWorldObjectSessionNotFound,
                    $"User with user ID: {command.UserID} has no session");

            // Validate player instance existence
            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.DestroyWorldObjectPlayerInstanceNotFound,
                    $"User with user ID: {command.UserID} has no player instance");

            var target = worldContext.GetEntity(command.EntityInstanceID);
            var targetTransform = target?.GetComponent<TransformInstance>();
            if (target == null || targetTransform == null)
                throw new NotFound(
                    ApplicationCode.GameHandlerCode.DestroyWorldObjectTargetNotFound,
                    $"Entity {command.EntityInstanceID} not found.");

            // Same rule as placing: only inside the player's own personal room
            var ownership = player.GetComponent<OwnershipInstance>();
            var playerTransform = player.GetComponent<TransformInstance>();
            if (ownership == null
                || playerTransform == null
                || playerTransform.RoomSpatialID != ownership.PersonalRoomID
                || targetTransform.RoomSpatialID != ownership.PersonalRoomID)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.DestroyWorldObjectNotPersonalRoom,
                    $"Player {player.ID} can only destroy world objects in their own personal room.");

            // Only world objects that some placeable item creates can be turned back into that item
            var targetDef = cacheProvider.Entity.Get(target.DefinitionID);
            var itemDef = targetDef?.Type == EntityType.WorldObject
                ? cacheProvider.Item.GetAll().FirstOrDefault(i =>
                    i.Category == ItemCategory.Placeable
                    && i.PlaceableConfig?.EntityDefinitionID == target.DefinitionID)
                : null;
            if (itemDef == null)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.DestroyWorldObjectNotPickable,
                    $"Entity {target.ID} ({target.DefinitionID}) is not a placed world object.");

            entitySpawnService.Despawn(target);

            entitySpawnService.Spawn(
                new WorldItemCreateContext(
                    Guid.NewGuid().ToString(),
                    targetTransform.RoomSpatialID,
                    targetTransform.LayerZ,
                    targetTransform.Position,
                    new ItemInstance(
                        Guid.NewGuid().ToString(),
                        itemDef.Id,
                        1,
                        ItemQuality.Low,
                        itemDef.MaxDurability)));

            return Task.CompletedTask;
        }
        #endregion
    }
}
