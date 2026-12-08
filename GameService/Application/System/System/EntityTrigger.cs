using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Service.EntityService;
using Application.Service.MetaService;
using Application.Service.WorldService;
using Application.Service.WorldService.Creation;
using Application.System.Queue;
using Contract;
using Domain.Runtime.EntityDomain.Component;

namespace Application.System.System
{
    public class EntityTrigger
    {
        #region Attributes
        private readonly WorldContext worldContext;
        private readonly IEventBus eventBus;
        private readonly ItemService itemService;
        private readonly ProjectileService projectileService;
        private readonly TriggeredEffectService triggeredEffectService;
        private readonly EntitySpawnService entitySpawnService;
        private readonly InventoryService inventoryService;
        private readonly DeathService deathService;
        #endregion

        public EntityTrigger(
            WorldContext worldContext,
            IEventBus eventBus,
            ItemService itemService,
            ProjectileService projectileService,
            TriggeredEffectService triggeredEffectService,
            EntitySpawnService entitySpawnService,
            InventoryService inventoryService,
            DeathService deathService)
        {
            this.deathService = deathService;
            this.worldContext = worldContext;
            this.eventBus = eventBus;
            this.itemService = itemService;
            this.projectileService = projectileService;
            this.triggeredEffectService = triggeredEffectService;
            this.entitySpawnService = entitySpawnService;
            this.inventoryService = inventoryService;
        }

        #region Methods
        public void Apply(
            CommandBuffer commandBuffer,
            Action<Exception> onError)
        {
            while (commandBuffer.Results.TryDequeue(out var result))
            {
                // One failing result must not block the rest of the queue
                try
                {
                    switch (result)
                    {
                        case MovementResult movementRes:
                            ApplyMovement(movementRes, commandBuffer);
                            break;

                        case ItemActionResult itemActionRes:
                            ApplyItemAction(itemActionRes);
                            break;

                        case EntityExpiredResult entityExpiredRes:
                            ApplyEntityExpired(entityExpiredRes, commandBuffer);
                            break;

                        case VitalThresholdResult vitalThresholdRes:
                            ApplyVitalThreshold(vitalThresholdRes, commandBuffer);
                            break;

                        case EntityDespawnResult entityDespawnRes:
                            ApplyEntityDespawn(entityDespawnRes);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    onError(ex);
                }
            }
        }

        private void ApplyMovement(
            MovementResult result,
            CommandBuffer commandBuffer)
        {
            var entity = worldContext.GetEntity(result.EntityInstanceID);
            if (entity == null)
                return;

            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null)
                return;

            // Apply authoritative movement
            worldContext.EntityMove(
                entity.ID,
                result.FinalPosition,
                result.LayerZ);

            // Publish active movement position update
            if (transform.PositionChangedThisFrame)
            {
                eventBus.Publish(new EntityActedEvent(
                    entity.ID,
                    transform.RoomSpatialID,
                    transform.Position,
                    transform.FacingDirection,
                    transform.CurrentAction,
                    null
                ));
            }

            foreach (var touched in result.TriggeredEntities)
            {
                triggeredEffectService.OnEntityTouched(touched, entity);

                if (inventoryService.TryPickItem(entity, touched))
                {
                    commandBuffer.Commands.Enqueue(new EntityDespawnCommand(touched.ID, false));
                }
            }

            // Impact once per projectile on any touch or block (map tiles only block, they never trigger);
            // a non-moving projectile (e.g. an explosion) only ends on a touch, so it can't die from overlapping a wall.
            // Despawn queued first so a failed impact spawn can't keep it alive
            var projectile = entity.GetComponent<ProjectileInstance>();
            if (projectile != null
                && (result.TriggeredEntities.Count > 0 || (result.Blocked && projectile.Velocity > 0f)))
            {
                commandBuffer.Commands.Enqueue(new EntityDespawnCommand(entity.ID, false));

                projectileService.TryHandleImpact(entity);
            }
        }

        private void ApplyItemAction(
            ItemActionResult result)
        {
            var entity = worldContext.GetEntity(result.EntityInstanceID);
            if (entity == null) 
                return;

            // Execute the item usage logic
            itemService.Execute(entity, result.Context);

            // Grab the transform to get current position/facing direction
            var transform = entity.GetComponent<TransformInstance>();
            if (transform != null && result.Context.ItemDef.TriggeredAction.HasValue)
            {
                transform.ExecuteAction(
                    result.Context.ItemDef.TriggeredAction.Value,
                    result.Context.ItemDef.Id,
                    Constraint.LOCK_ACTION_DURATION);
            }
        }

        private void ApplyEntityExpired(
            EntityExpiredResult result,
            CommandBuffer commandBuffer)
        {
            var entity = worldContext.GetEntity(result.EntityInstanceID);
            if (entity == null) 
                return;

            // Despawn first so a failed impact spawn can't keep it alive
            commandBuffer.Commands.Enqueue(new EntityDespawnCommand(entity.ID, false));

            // Apply projectile logic
            projectileService.TryHandleImpact(entity);
        }

        private void ApplyVitalThreshold(
            VitalThresholdResult result,
            CommandBuffer commandBuffer)
        {
            switch (result.Outcome)
            {
                case DeathOutcome.Entity:
                    commandBuffer.Commands.Enqueue(new EntityDespawnCommand(result.EntityInstanceID, true));
                    break;

                case DeathOutcome.Player:
                    var player = worldContext.GetEntity(result.EntityInstanceID);
                    if (player != null)
                        deathService.ApplyPlayerDeath(player);
                    break;

                case DeathOutcome.None:
                default:
                    break;
            }
        }

        private void ApplyEntityDespawn(
            EntityDespawnResult result)
        {
            var entity = worldContext.GetEntity(result.EntityInstanceID);
            if (entity == null)
                return;

            if (result.TriggerDeathLogic)
            {
                var transform = entity.GetComponent<TransformInstance>();

                if (transform != null)
                {
                    var drops = inventoryService.DropAllItems(entity);

                    foreach (var item in drops)
                    {
                        entitySpawnService.Spawn(
                            new WorldItemCreateContext(
                                Guid.NewGuid().ToString(),
                                transform.RoomSpatialID,
                                transform.LayerZ,
                                transform.Position,
                                item));
                    }
                }
            }

            entitySpawnService.Despawn(entity);
        }
        #endregion
    }
}