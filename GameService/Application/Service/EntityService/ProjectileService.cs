using Application.Interface.Cache;
using Application.Service.WorldService;
using Application.Service.WorldService.Creation;
using Application.System.Abstraction;
using Application.System.Queue;
using Contract.Common;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;

namespace Application.Service.EntityService
{
    public class ProjectileService : ITickService
    {
        #region Attributes
        private readonly WorldContext worldContext;
        private readonly EntitySpawnService entitySpawnService;
        private readonly ICacheProvider cacheProvider;
        #endregion

        #region Properties
        #endregion

        public ProjectileService(
            WorldContext worldContext, 
            EntitySpawnService entitySpawnService,
            ICacheProvider cacheProvider)
        {
            this.worldContext = worldContext;
            this.entitySpawnService = entitySpawnService;
            this.cacheProvider = cacheProvider;
        }

        #region Methods
        public void Tick(
            float dt,
            CommandBuffer commandBuffer)
        {
            var entities = worldContext.GetEntities().ToList();

            foreach (var entity in entities)
            {
                var command = CreateProjectileMovementCommand(dt, entity);

                if (command != null)
                {
                    commandBuffer.Commands.Enqueue(command.Value);
                }
            }
        }

        public bool TryHandleImpact(
            EntityInstance entity)
        {
            var projectile = entity.GetComponent<ProjectileInstance>();
            if (projectile == null || projectile.Impacted)
                return false;

            // The despawn lands a tick later, so a hit and an expiry in between must not spawn a second impact
            projectile.Impacted = true;

            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null)
                return false;

            if (string.IsNullOrEmpty(projectile.OnImpactSpawnEntityDefinitionID))
                return true;

            // Put the impact's collision center on the projectile's collision center (center = anchor + collision offset)
            Vector2 center = transform.Position;
            var collision = entity.GetComponent<CollisionInstance>();
            if (collision != null)
                center += collision.CollisionOffset;

            var impactCollision = cacheProvider.Collision.GetByEntity(projectile.OnImpactSpawnEntityDefinitionID);
            if (impactCollision != null)
                center -= new Vector2(impactCollision.OffsetX, impactCollision.OffsetY);

            // Projectile context so the factory accepts projectile children; other types only read the base fields
            entitySpawnService.Spawn(
                new ProjectileEntityCreateContext(
                    Guid.NewGuid().ToString(),
                    projectile.OnImpactSpawnEntityDefinitionID,
                    transform.RoomSpatialID,
                    transform.LayerZ,
                    center,
                    Vector2.Zero,
                    entity.GetComponent<TriggeredEffectInstance>()?.SourceEntityID ?? entity.ID)
                {
                    // Impact spawns (explosions) hit as hard as the weapon that fired the projectile
                    Multiplier = entity.GetComponent<TriggeredEffectInstance>()?.Multiplier ?? 1f
                });

            return true;
        }

        private MovementCommand? CreateProjectileMovementCommand(
            float dt,
            EntityInstance entity)
        {
            var projectile = entity.GetComponent<ProjectileInstance>();
            if (projectile == null || projectile.Impacted) return null; // waiting for its despawn

            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null) return null;

            var collision = entity.GetComponent<CollisionInstance>();
            if (collision == null) return null;

            var velocityVector = projectile.Direction * projectile.Velocity;
            var desired = transform.Position + (velocityVector * dt);

            var body = new CollisionBody(
                entity.ID,
                transform.RoomSpatialID,
                transform.Position,
                collision.CollisionOffset,
                transform.LayerZ,
                collision.CollisionShape,
                collision.Layer,
                collision.Mask);

            return new MovementCommand(entity.ID, body, desired);
        }
        #endregion
    }
}