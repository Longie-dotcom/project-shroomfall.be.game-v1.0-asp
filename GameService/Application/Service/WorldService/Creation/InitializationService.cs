using Application.Interface.Cache;
using Application.Service.EntityService;
using Application.Service.WorldService.Factory;
using Contract.Enum.WorldDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.WorldDomain.Spatial;
using ResponseCode;

namespace Application.Service.WorldService.Creation
{
    public class RoomInstance
    {
        public RoomSpatial Room { get; set; } = default!;
        public List<EntityInstance> Entities { get; set; } = new List<EntityInstance>();
    }

    public class InitializationService
    {
        #region Attributes
        private readonly Random random;
        private readonly ICacheProvider cacheProvider;
        private readonly CollisionService collisionService;
        private readonly EntityInstanceFactory entityInstanceFactory;
        private readonly RoomSpatialFactory roomSpatialFactory;
        private readonly ResidencyService residencyService;
        private readonly EntitySpawnService entitySpawnService;
        #endregion

        #region Properties
        #endregion

        public InitializationService(
            ICacheProvider cacheProvider,
            CollisionService collisionService,
            EntityInstanceFactory entityInstanceFactory,
            RoomSpatialFactory roomSpatialFactory,
            ResidencyService residencyService,
            EntitySpawnService entitySpawnService)
        {
            random = new Random();
            this.cacheProvider = cacheProvider;
            this.collisionService = collisionService;
            this.entityInstanceFactory = entityInstanceFactory;
            this.roomSpatialFactory = roomSpatialFactory;
            this.residencyService = residencyService;
            this.entitySpawnService = entitySpawnService;
        }

        #region Methods
        // Returns the spawned player's id (null when no player was spawned)
        public string? InitializeRoom(
            string roomDefinitionId,
            string roomSpatialId,
            RoomLifecyclePolicy lifecyclePolicy,
            string? userId = null,
            Action<EntityInstance>? configurePlayer = null)
        {
            // Spawn Entities
            var pendingEntities = new List<EntityInstance>();
            var ownerId = SpawnEntities(roomDefinitionId, roomSpatialId, pendingEntities, userId);

            // Runs before the room is registered, because a new persistent room is saved straight away
            var player = ownerId == null ? null : pendingEntities.FirstOrDefault(e => e.ID == ownerId);
            if (player != null)
                configurePlayer?.Invoke(player);

            // Create Room
            var room = roomSpatialFactory.Create(roomDefinitionId, roomSpatialId, ownerId);

            // Register creation on RAM
            residencyService.RegisterRuntimeRoom(
                new RoomInstance { Room = room, Entities = pendingEntities },
                lifecyclePolicy);

            return ownerId;
        }

        private string? SpawnEntities(
            string roomDefId,
            string roomSpatialId,
            List<EntityInstance> buffer,
            string? userId = null)
        {
            var roomDef = cacheProvider.Room.Get(roomDefId);
            if (roomDef == null)
                throw new InternalException(
                    ApplicationCode.InitializationServiceCode.RoomDefinitionNotFound,
                    $"Room generation aborted. Master definition blueprint for ID '{roomDefId}' could not be loaded from store.");

            string? ownerId = null;

            var rules = cacheProvider.Room.GetSpawnRules(roomDefId);
            foreach (var rule in rules)
            {
                // Prevent spawning players if no userId is provided, or if already spawned one
                if (rule.Type == SpawnRuleType.Player && (string.IsNullOrEmpty(userId) || ownerId != null))
                    continue;

                // Entry spawns (FromRoomDefinitionID set) are only for room travel, never for a new player
                if (rule.Type == SpawnRuleType.Player && rule.FromRoomDefinitionID != null)
                    continue;

                // Enforce exactly 1 spawn for Players, regardless of what the blueprint says.
                int count = rule.Type == SpawnRuleType.Player ? 1 : random.Next(rule.MinCount, rule.MaxCount + 1);

                for (int i = 0; i < count; i++)
                {
                    // Resolve the spawned position
                    var (pos, layerZ) = entitySpawnService.ResolveRulePosition(roomDef.Id, rule);

                    // Checking spawn type to create context
                    WorldEntityCreateContext context;
                    if (rule.Type == SpawnRuleType.Player && !string.IsNullOrEmpty(userId))
                    {
                        ownerId = $"{userId}_{Guid.NewGuid()}_{rule.EntityDefinitionID}";
                        context = new PlayerEntityCreateContext(
                            ownerId, 
                            rule.EntityDefinitionID,
                            roomSpatialId,
                            layerZ,
                            pos, 
                            userId, 
                            roomSpatialId);
                    }
                    else
                    {
                        context = new WorldEntityCreateContext(
                            $"{Guid.NewGuid()}_{rule.EntityDefinitionID}",
                            rule.EntityDefinitionID,
                            roomSpatialId,
                            layerZ, 
                            pos);
                    }

                    // Create entity based on context and validate spawn position
                    var entity = entityInstanceFactory.Create(context);

                    var transform = entity.GetComponent<TransformInstance>();
                    if (transform == null)
                        throw new InternalException(
                            ApplicationCode.InitializationServiceCode.TransformComponentMissing,
                            $"Spawning failed. Entity blueprint '{rule.EntityDefinitionID}' lacks a required TransformInstance component.");

                    var collision = entity.GetComponent<CollisionInstance>();
                    if (collision == null)
                        throw new InternalException(
                            ApplicationCode.InitializationServiceCode.CollisionComponentMissing,
                            $"Spawning failed. Entity blueprint '{rule.EntityDefinitionID}' lacks a required CollisionInstance component.");

                    var spawnBody = new CollisionBody(
                        entity.ID,
                        roomSpatialId,
                        pos,
                        collision.CollisionOffset,
                        layerZ,
                        collision.CollisionShape,
                        collision.Layer,
                        collision.Mask);

                    collisionService.SpawnAtNearestValidPosition(
                        spawnBody,
                        transform,
                        roomDef.Id,
                        buffer,
                        5);

                    buffer.Add(entity);
                }
            }

            return ownerId;
        }
        #endregion
    }
}