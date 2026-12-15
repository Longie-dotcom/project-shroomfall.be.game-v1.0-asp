using Application.Interface.Cache;
using Application.Interface.Cache.EntityDomain;
using Application.Interface.Cache.EntityDomain.Component;
using Application.Interface.Cache.LocalizationDomain;
using Application.Interface.Cache.MetaDomain;
using Application.Interface.Cache.WorldDomain;
using Application.Interface.Utility;
using Contract.DTO.Messaging;
using Domain.DomainException;
using ResponseCode;

namespace Infrastructure.Cache
{
    public class CacheProvider : ICacheProvider
    {
        #region Attributes
        private readonly ITelemetryQueue telemetryQueue;

        private readonly IAICache aiCache;
        private readonly IAppearanceCache appearanceCache;
        private readonly ICollisionCache collisionCache;
        private readonly ICharacteristicCache characteristicCache;
        private readonly IInventoryCache inventoryCache;
        private readonly ILifetimeCache lifetimeCache;
        private readonly IProjectileCache projectileCache;
        private readonly ITriggeredEffectCache triggeredEffectCache;
        private readonly IEntityCache entityCache;
        private readonly ILocaleCache localeCache;
        private readonly IEffectCache effectCache;
        private readonly IItemCache itemCache;
        private readonly IRoomCache roomCache;
        private readonly IRunCache runCache;

        // Static because CacheProvider is scoped while the caches it fills are singletons
        private static readonly SemaphoreSlim reloadLock = new(1, 1);
        private static long loadedVersion;
        #endregion

        #region Properties
        public IAICache AI => aiCache;
        public IAppearanceCache Appearance => appearanceCache;
        public ICollisionCache Collision => collisionCache;
        public ICharacteristicCache Characteristic => characteristicCache;
        public IInventoryCache Inventory => inventoryCache;
        public ILifetimeCache Lifetime => lifetimeCache;
        public IProjectileCache Projectile => projectileCache;
        public ITriggeredEffectCache TriggeredEffect => triggeredEffectCache;
        public IEntityCache Entity => entityCache;
        public ILocaleCache Locale => localeCache;
        public IEffectCache Effect => effectCache;
        public IItemCache Item => itemCache;
        public IRoomCache Room => roomCache;
        public IRunCache Run => runCache;
        public long Version => Interlocked.Read(ref loadedVersion);
        #endregion

        public CacheProvider(
            ITelemetryQueue telemetryQueue,

            IAICache aiCache,
            IAppearanceCache appearanceCache,
            ICollisionCache collisionCache,
            ICharacteristicCache characteristicCache,
            IInventoryCache inventoryCache,
            ILifetimeCache lifetimeCache,
            IProjectileCache projectileCache,
            ITriggeredEffectCache triggeredEffectCache,
            IEntityCache entityCache,
            ILocaleCache localeCache,
            IEffectCache effectCache,
            IItemCache itemCache,
            IRoomCache roomCache,
            IRunCache runCache)
        {
            this.telemetryQueue = telemetryQueue;

            this.aiCache = aiCache;
            this.appearanceCache = appearanceCache;
            this.collisionCache = collisionCache;
            this.characteristicCache = characteristicCache;
            this.inventoryCache = inventoryCache;
            this.lifetimeCache = lifetimeCache;
            this.projectileCache = projectileCache;
            this.triggeredEffectCache = triggeredEffectCache;
            this.entityCache = entityCache;
            this.localeCache = localeCache;
            this.effectCache = effectCache;
            this.itemCache = itemCache;
            this.roomCache = roomCache;
            this.runCache = runCache;
        }

        #region Methods
        public async Task LoadAllAsync(
            DefinitionCacheDTO dto)
        {
            await reloadLock.WaitAsync();
            try
            {
                // Hydrate caches
                aiCache.Load(dto.AIs);
                appearanceCache.Load(dto.Appearances);
                collisionCache.Load(dto.Collisions);
                characteristicCache.Load(dto.Characteristics);
                inventoryCache.Load(dto.Inventories);
                lifetimeCache.Load(dto.Lifetimes);
                projectileCache.Load(dto.Projectiles);
                triggeredEffectCache.Load(dto.TriggeredEffects);
                entityCache.Load(dto.Entities);
                localeCache.Load(dto.Locales);
                effectCache.Load(dto.Effects);
                itemCache.Load(dto.Items);
                roomCache.Load(dto.Rooms, dto.Cells, dto.EntitySpawnRules);
                runCache.Load(dto.Runs, dto.RunLevels);
                Interlocked.Exchange(ref loadedVersion, dto.Version);

                telemetryQueue.EnqueueAlert(
                    InfrastructureCode.CacheProviderCode.LoadSuccess,
                    "Global caches successfully hydrated with metadata definitions.",
                    TelemetrySeverity.Info);
            }
            catch (Exception ex) when (ex is not InternalException)
            {
                throw new InternalException(
                    InfrastructureCode.CacheProviderCode.LoadFailed,
                    $"Critical failure occurred during global cache hydration (LoadAllAsync): {ex.Message}");
            }
            finally
            {
                reloadLock.Release();
            }
        }

        public async Task<DeltaResult> ApplyDeltaAsync(
            DefinitionDeltaDTO delta)
        {
            await reloadLock.WaitAsync();
            try
            {
                var current = Interlocked.Read(ref loadedVersion);
                if (delta.Version <= current)
                    return DeltaResult.AlreadyApplied;
                if (delta.BaseVersion != current)
                    return DeltaResult.VersionGap;

                var c = delta.Changes;

                // ENTITIES: an entity and its components are replaced together
                if (delta.FullEntities || delta.EntityIDs.Count > 0)
                {
                    var ids = delta.FullEntities ? null : delta.EntityIDs.ToHashSet();
                    entityCache.Load(Merge(entityCache.GetAll(), x => x.Id, ids, c.Entities));
                    aiCache.Load(Merge(aiCache.GetAll(), x => x.EntityDefinitionID, ids, c.AIs));
                    appearanceCache.Load(Merge(appearanceCache.GetAll(), x => x.EntityDefinitionID, ids, c.Appearances));
                    collisionCache.Load(Merge(collisionCache.GetAll(), x => x.EntityDefinitionID, ids, c.Collisions));
                    characteristicCache.Load(Merge(characteristicCache.GetAll(), x => x.EntityDefinitionID, ids, c.Characteristics));
                    inventoryCache.Load(Merge(inventoryCache.GetAll(), x => x.EntityDefinitionID, ids, c.Inventories));
                    lifetimeCache.Load(Merge(lifetimeCache.GetAll(), x => x.EntityDefinitionID, ids, c.Lifetimes));
                    projectileCache.Load(Merge(projectileCache.GetAll(), x => x.EntityDefinitionID, ids, c.Projectiles));
                    triggeredEffectCache.Load(Merge(triggeredEffectCache.GetAll(), x => x.EntityDefinitionID, ids, c.TriggeredEffects));
                }

                if (delta.FullItems || delta.ItemIDs.Count > 0)
                    itemCache.Load(Merge(itemCache.GetAll(), x => x.Id, delta.FullItems ? null : delta.ItemIDs.ToHashSet(), c.Items));

                if (delta.FullEffects || delta.EffectIDs.Count > 0)
                    effectCache.Load(Merge(effectCache.GetAll(), x => x.Id, delta.FullEffects ? null : delta.EffectIDs.ToHashSet(), c.Effects));

                if (delta.FullRooms)
                    roomCache.Load(c.Rooms, c.Cells, c.EntitySpawnRules);
                else if (delta.RoomIDs.Count > 0)
                    roomCache.Apply(delta.RoomIDs, c.Rooms, c.Cells, c.EntitySpawnRules);

                if (delta.FullLocales)
                    localeCache.Load(c.Locales);

                if (delta.FullRuns)
                    runCache.Load(c.Runs, c.RunLevels);

                Interlocked.Exchange(ref loadedVersion, delta.Version);
                return DeltaResult.Applied;
            }
            catch (Exception ex) when (ex is not InternalException)
            {
                throw new InternalException(
                    InfrastructureCode.CacheProviderCode.LoadFailed,
                    $"Critical failure occurred while applying definition release {delta.Version}: {ex.Message}");
            }
            finally
            {
                reloadLock.Release();
            }
        }

        // Keeps every current entry whose definition was not touched, then adds the new copies. ids == null means the whole category was resent.
        private static List<T> Merge<T>(
            IEnumerable<T> current,
            Func<T, string> rootOf,
            HashSet<string>? ids,
            List<T> changed)
        {
            if (ids == null)
                return changed;

            return current
                .Where(x => !ids.Contains(rootOf(x)))
                .Concat(changed)
                .ToList();
        }
        #endregion
    }
}