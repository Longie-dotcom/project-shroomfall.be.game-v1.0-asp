using Application.Interface.Cache.EntityDomain;
using Application.Interface.Cache.EntityDomain.Component;
using Application.Interface.Cache.LocalizationDomain;
using Application.Interface.Cache.MetaDomain;
using Application.Interface.Cache.WorldDomain;
using Contract.DTO.Messaging;

namespace Application.Interface.Cache
{
    public enum DeltaResult
    {
        Applied,
        AlreadyApplied, // older or duplicate release: nothing to do
        VersionGap      // a release was missed: the caller must request a full resync
    }

    public interface ICacheProvider
    {
        // The definition version currently loaded (0 = nothing loaded yet)
        long Version { get; }

        Task LoadAllAsync(
            DefinitionCacheDTO dto);

        Task<DeltaResult> ApplyDeltaAsync(
            DefinitionDeltaDTO delta);

        IAICache AI { get; }
        IAppearanceCache Appearance { get; }
        ICollisionCache Collision { get; }
        ICharacteristicCache Characteristic { get; }
        IInventoryCache Inventory { get; }
        ILifetimeCache Lifetime { get; }
        IProjectileCache Projectile { get; }
        ITriggeredEffectCache TriggeredEffect { get; }
        IEntityCache Entity { get; }

        ILocaleCache Locale { get; }

        IEffectCache Effect { get; }
        IItemCache Item { get; }

        IRoomCache Room { get; }
        IRunCache Run { get; }
    }
}
