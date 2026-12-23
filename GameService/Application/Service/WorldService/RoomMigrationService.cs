using Application.Interface.Cache;
using Application.Interface.Realtime.Managers;
using Application.Service.EntityService;
using Application.Service.WorldService.Creation;
using Application.Service.WorldService.Persistence;
using AutoMapper;
using Contract.Common;
using Contract.DTO.Runtime.EntityDomain;
using Contract.DTO.Runtime.WorldDomain;
using Contract.Enum.WorldDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.WorldDomain.Spatial;
using Microsoft.Extensions.DependencyInjection;
using ResponseCode;

namespace Application.Service.WorldService
{
    public class RoomMigrationService
    {
        #region Attributes
        private readonly IMapper mapper;
        private readonly ResidencyService residencyService;
        private readonly EntitySpawnService entitySpawnService;
        private readonly IConnectionManager connectionManager;
        private readonly ICacheProvider cacheProvider;
        private readonly CollisionService collisionService;
        private readonly WorldContext worldContext;
        private readonly IServiceScopeFactory scopeFactory;
        #endregion

        #region Properties
        #endregion

        public RoomMigrationService(
            IMapper mapper,
            ResidencyService residencyService,
            EntitySpawnService entitySpawnService,
            IConnectionManager connectionManager,
            ICacheProvider cacheProvider,
            CollisionService collisionService,
            WorldContext worldContext,
            IServiceScopeFactory scopeFactory)
        {
            this.mapper = mapper;
            this.residencyService = residencyService;
            this.entitySpawnService = entitySpawnService;
            this.connectionManager = connectionManager;
            this.cacheProvider = cacheProvider;
            this.collisionService = collisionService;
            this.worldContext = worldContext;
            this.scopeFactory = scopeFactory;
        }

        #region Methods
        public async Task<RoomInstanceDTO> EnterRoomAsync(
            EntityInstance player,
            string destinationRoomId,
            bool useEntrySpawn = false)
        {
            var transform = player.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.RoomMigrationServiceCode.TransformMissing,
                    $"Entity '{player.ID}' has no TransformInstance.");

            // Bring target room into memory
            var roomSnapshot = await residencyService.EnsureRoomLoaded(destinationRoomId);

            // Ensure player loaded
            residencyService.EnsurePlayerResident(player, destinationRoomId);

            // Restore old room id
            var oldRoomId = transform.RoomSpatialID;

            // Entry spawns only apply to real room-to-room travel; the old room is still loaded at this point
            var fromRoomDefinitionId = useEntrySpawn && oldRoomId != destinationRoomId
                ? worldContext.GetRoom(oldRoomId)?.DefinitionID
                : null;

            // Resolve valid spawn by rules
            var (spawnPosition, layerZ) = ResolvePlayerSpawn(roomSnapshot.Room, player, transform, roomSnapshot.Entities, fromRoomDefinitionId);

            // Standard live gameplay room-to-room migration (works perfectly for same-room teleports too!)
            entitySpawnService.TransitionRoom(player, destinationRoomId, spawnPosition, layerZ);

            // Only leave old groups/leases if we ACTUALLY changed rooms
            if (oldRoomId != destinationRoomId)
            {
                await residencyService.PlayerLeaveRoomAsync(oldRoomId, player.ID);
            }

            // Update ongoing tracking layers (Safe to call repeatedly, it uses HashSet)
            await residencyService.PlayerJoinRoomAsync(destinationRoomId, player.ID);

            var ownership = player.GetComponent<OwnershipInstance>();
            if (ownership != null)
            {
                var connectionId = connectionManager.Get(ownership.UserID);
                if (connectionId != null)
                {
                    if (oldRoomId != destinationRoomId)
                        await connectionManager.Ungroup(connectionId, oldRoomId);

                    await connectionManager.Group(connectionId, destinationRoomId);
                }
            }

            return BuildDTO(roomSnapshot);
        }

        public async Task<RoomInstanceDTO> RejoinRoomAsync(
            EntityInstance player)
        {
            // Keeps the player where they are (unlike EnterRoomAsync): only puts the connection back in the room's group and returns a fresh snapshot
            var transform = player.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.RoomMigrationServiceCode.TransformMissing,
                    $"Entity '{player.ID}' has no TransformInstance.");

            var roomInstance = await residencyService.EnsureRoomLoaded(transform.RoomSpatialID);
            await residencyService.PlayerJoinRoomAsync(transform.RoomSpatialID, player.ID);

            var ownership = player.GetComponent<OwnershipInstance>();
            var connectionId = ownership == null ? null : connectionManager.Get(ownership.UserID);
            if (connectionId != null)
                await connectionManager.Group(connectionId, transform.RoomSpatialID);

            return BuildDTO(roomInstance);
        }

        public async Task PlayerQuitGame(
            string roomId,
            string userId,
            EntityInstance player)
        {
            // Freeze active engine loops first
            entitySpawnService.Despawn(player);

            // Sever this specific connection from SignalR updates and clear it from our tracking state
            var connectionId = connectionManager.Get(userId);
            if (connectionId != null)
            {
                await connectionManager.Ungroup(connectionId, roomId);
                connectionManager.Remove(userId, connectionId);
            }

            // Release the room residency lease
            await residencyService.PlayerLeaveRoomAsync(roomId, player.ID);

            // A tutorial room belongs to this player alone and is never saved; the next load builds a fresh one
            if (TutorialService.IsTutorialRoom(roomId))
                await residencyService.DestroyRoom(roomId);

            // Save the frozen player to cold storage; EntityPersistence is scoped (it holds a unit of work), this service is a singleton
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<EntityPersistence>().SaveManyAsync(new List<EntityInstance> { player });
        }

        private (Vector2 position, int layerZ) ResolvePlayerSpawn(
            RoomSpatial room,
            EntityInstance player,
            TransformInstance transform,
            IEnumerable<EntityInstance> roomEntities,
            string? fromRoomDefinitionId)
        {
            var roomDefinition = cacheProvider.Room.Get(room.DefinitionID);
            if (roomDefinition == null)
                throw new InternalException(
                    ApplicationCode.RoomMigrationServiceCode.RoomDefinitionNotFound,
                    $"Room spatial '{room.ID}' references unknown room definition '{room.DefinitionID}'.");

            var spawnRules = cacheProvider.Room.GetSpawnRules(room.DefinitionID);
            var playerRules = spawnRules.Where(r => r.Type == SpawnRuleType.Player).ToList();
            var playerSpawnRule =
                (fromRoomDefinitionId != null ? playerRules.FirstOrDefault(r => r.FromRoomDefinitionID == fromRoomDefinitionId) : null)
                ?? playerRules.FirstOrDefault(r => r.FromRoomDefinitionID == null)
                ?? playerRules.FirstOrDefault();
            if (playerSpawnRule == null)
                throw new InternalException(
                    ApplicationCode.RoomMigrationServiceCode.PlayerSpawnRuleMissing,
                    $"Room definition '{roomDefinition.Id}' does not define a player spawn rule.");

            int x = Random.Shared.Next(playerSpawnRule.MinX, playerSpawnRule.MaxX + 1);
            int y = Random.Shared.Next(playerSpawnRule.MinY, playerSpawnRule.MaxY + 1);

            var cell = cacheProvider.Room.GetTopCell(roomDefinition.Id, x, y);
            if (cell == null)
                throw new InternalException(
                    ApplicationCode.RoomMigrationServiceCode.SpawnCellNotFound,
                    $"No valid spawn cell exists at ({x}, {y}) in room definition '{roomDefinition.Id}'.");

            var initialPosition = new Vector2(x, y);
            int initialLayerZ = cell.Z;

            var collisionInstance = player.GetComponent<CollisionInstance>();
            if (collisionInstance != null)
            {
                var collisionBody = new CollisionBody(
                    player.ID,
                    room.ID,
                    initialPosition,
                    collisionInstance.CollisionOffset,
                    initialLayerZ,
                    collisionInstance.CollisionShape,
                    collisionInstance.Layer,
                    collisionInstance.Mask);

                // Pass the real transform instance so collisionService can set the valid position directly
                collisionService.SpawnAtNearestValidPosition(
                    collisionBody,
                    transform,
                    room.DefinitionID,
                    roomEntities);

                return (transform.Position, transform.LayerZ);
            }

            return (initialPosition, initialLayerZ);
        }

        private RoomInstanceDTO BuildDTO(
            RoomInstance roomInstance)
        {
            return new RoomInstanceDTO()
            {
                Room = mapper.Map<RoomSpatialDTO>(roomInstance.Room),
                Entities = mapper.Map<List<EntityInstanceDTO>>(roomInstance.Entities)
            };
        }
        #endregion
    }
}