using Application.Interface.Cache;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Service.EntityService;
using Application.Service.WorldService;
using Application.Service.WorldService.Creation;
using Application.System.Abstraction;
using Application.System.Queue;
using Contract;
using Contract.Common;
using Contract.DTO.Definition.MetaDomain;
using Contract.Enum.EntityDomain;
using Contract.Enum.MetaDomain.Effect;
using Contract.Enum.MetaDomain.Item;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.MetaDomain;
using ResponseCode;

namespace Application.Service.MetaService
{
    public readonly struct ItemUsageActionContext
    {
        public ItemInstance Item { get; }
        public ItemDefinitionDTO ItemDef { get; }
        public ItemUsageAction Type { get; }
        public Vector2? TargetVector { get; }
        public EquipmentSlot? Slot { get; }

        public ItemUsageActionContext(
            ItemInstance item,
            ItemDefinitionDTO itemDef,
            ItemUsageAction type,
            Vector2? targetVector = null,
            EquipmentSlot? slot = null)
        {
            Item = item;
            ItemDef = itemDef;
            Type = type;
            TargetVector = targetVector;
            Slot = slot;
        }
    }

    public class ItemService : ITickService
    {
        #region Attributes
        private const float PLACEMENT_GRID_SIZE = 0.5f;

        private readonly WorldContext worldContext;
        private readonly ICacheProvider cacheProvider;
        private readonly EntitySpawnService entitySpawnService;
        private readonly EffectService effectService;
        private readonly InventoryService inventoryService;
        private readonly CharacteristicService characteristicService;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public ItemService(
            WorldContext worldContext,
            ICacheProvider cacheProvider,
            EntitySpawnService entitySpawnService,
            EffectService effectService,
            InventoryService inventoryService,
            CharacteristicService characteristicService,
            IEventBus eventBus)
        {
            this.eventBus = eventBus;
            this.worldContext = worldContext;
            this.cacheProvider = cacheProvider;
            this.entitySpawnService = entitySpawnService;
            this.effectService = effectService;
            this.inventoryService = inventoryService;
            this.characteristicService = characteristicService;
        }

        #region Methods
        public void Tick(
            float dt,
            CommandBuffer commandBuffer)
        {
            var entities = worldContext.GetEntities().ToList();

            foreach (var entity in entities)
            {
                var characteristic = entity.GetComponent<CharacteristicInstance>();
                if (characteristic == null)
                    continue;

                var actionState = entity.GetComponent<ActionInstance>();
                if (actionState == null)
                    continue;

                if (!actionState.CanUseItems)
                {
                    actionState.ClearItemUseIntent();
                    continue;
                }

                // 1. Update active cooldown timers on the instance
                if (actionState.ActiveCooldowns.Count > 0)
                {
                    var keys = actionState.ActiveCooldowns.Keys.ToList();
                    foreach (var key in keys)
                    {
                        actionState.ActiveCooldowns[key] -= dt;
                        if (actionState.ActiveCooldowns[key] <= 0f)
                        {
                            actionState.ActiveCooldowns.Remove(key);
                        }
                    }
                }

                // 2. Process pending item uses
                if (actionState.PendingItemUseID != null)
                {
                    var inventory = entity.GetComponent<InventoryInstance>();
                    var item = inventory?.Items.FirstOrDefault(i => i.ID == actionState.PendingItemUseID);

                    // If the item isn't in their inventory, clear the intent and jump to the next entity
                    if (item == null)
                    {
                        actionState.ClearItemUseIntent();
                        continue; // CRITICAL: Use 'continue' instead of 'return'
                    }

                    // 3. Cooldown Gatekeeper Check
                    if (actionState.IsOnCooldown(item.ID))
                    {
                        actionState.ClearItemUseIntent();
                        continue;
                    }

                    var itemDef = cacheProvider.Item.Get(item.DefinitionID);
                    if (itemDef == null)
                    {
                        actionState.ClearItemUseIntent();
                        continue; // CRITICAL: Use 'continue' instead of 'return'
                    }

                    // Create the correct usage action object based on the enum intent and available data
                    ItemUsageActionContext context = new ItemUsageActionContext(
                        item,
                        itemDef,
                        actionState.ItemUsageAction,
                        actionState.PendingTargetPosition,
                        actionState.PendingUnequippedSlot);

                    // Enqueue the command with the typed action object
                    commandBuffer.Commands.Enqueue(new ItemActionCommand(
                        entity.ID,
                        context));

                    var cdr = characteristic.GetCore(AttributeType.CooldownReduction); // e.g., 0.20 for 20% reduction

                    // Calculate actual duration: e.g., Cooldown * (1 - 0.20)
                    float modifiedCooldown = Constraint.ITEM_COOLDOWN_VALUE * (1f - cdr);

                    actionState.ApplyCooldown(item.ID, MathF.Max(0f, modifiedCooldown));

                    // Clear the intent
                    actionState.ClearItemUseIntent();
                }
            }
        }
        #endregion

        #region Crafting
        public void Craft(
            EntityInstance entity,
            string itemDefinitionId)
        {
            var itemDef = cacheProvider.Item.Get(itemDefinitionId);
            if (itemDef == null)
                throw new NotFound(
                    ApplicationCode.ItemServiceCode.CraftItemDefinitionNotFound,
                    $"Item definition {itemDefinitionId} not found.");

            if (itemDef.RequiredMaterials.Count == 0)
                throw new BadRequest(
                    ApplicationCode.ItemServiceCode.CraftItemNotCraftable,
                    $"Item definition {itemDefinitionId} has no recipe.");

            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.CraftMissingTransform,
                    $"Entity {entity.ID} missing TransformInstance when crafting.");

            var inventory = entity.GetComponent<InventoryInstance>();
            if (inventory == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.CraftMissingInventory,
                    $"Entity {entity.ID} missing InventoryInstance when crafting.");

            // 1. Validate every material first so nothing is consumed on a failed craft (equipped items don't count)
            foreach (var material in itemDef.RequiredMaterials)
            {
                int owned = inventory.Items
                    .Where(i => i.DefinitionID == material.MaterialItemDefinitionID && !i.IsEquipped())
                    .Sum(i => i.Amount);

                if (owned < material.Quantity)
                    throw new BadRequest(
                        ApplicationCode.ItemServiceCode.CraftNotEnoughMaterials,
                        $"Entity {entity.ID} needs {material.Quantity} of {material.MaterialItemDefinitionID}, has {owned}.");
            }

            // 2. Consume materials, one unit at a time across stacks
            foreach (var material in itemDef.RequiredMaterials)
            {
                int remaining = material.Quantity;
                var stacks = inventory.Items
                    .Where(i => i.DefinitionID == material.MaterialItemDefinitionID && !i.IsEquipped())
                    .ToList();

                foreach (var stack in stacks)
                {
                    while (remaining > 0 && stack.Amount > 0)
                    {
                        inventoryService.DeductItem(entity, stack);
                        remaining--;
                    }

                    if (remaining == 0)
                        break;
                }
            }

            // 3. Drop the crafted item at the entity's position
            var crafted = new ItemInstance(
                Guid.NewGuid().ToString(),
                itemDef.Id,
                1,
                ItemQuality.Low,
                itemDef.MaxDurability);

            entitySpawnService.Spawn(
                new WorldItemCreateContext(
                    Guid.NewGuid().ToString(),
                    transform.RoomSpatialID,
                    transform.LayerZ,
                    transform.Position,
                    crafted));
        }
        #endregion

        #region Trading
        public void Buy(
            EntityInstance entity,
            string itemDefinitionId)
        {
            var itemDef = GetTradableDefinition(itemDefinitionId);
            var economic = GetEconomic(entity);

            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.BuyMissingTransform,
                    $"Entity {entity.ID} missing TransformInstance when buying.");

            if (!economic.TrySpendMoney(itemDef.TradingConfig!.Price))
                throw new BadRequest(
                    ApplicationCode.ItemServiceCode.BuyNotEnoughMoney,
                    $"Entity {entity.ID} needs {itemDef.TradingConfig.Price}, has {economic.CurrentMoney}.");

            eventBus.Publish(new EconomicUpdatedEvent(entity.ID, economic.CurrentMoney));

            // Drop the bought item at the entity's position, same as crafting
            var bought = new ItemInstance(
                Guid.NewGuid().ToString(),
                itemDef.Id,
                1,
                ItemQuality.Low,
                itemDef.MaxDurability);

            entitySpawnService.Spawn(
                new WorldItemCreateContext(
                    Guid.NewGuid().ToString(),
                    transform.RoomSpatialID,
                    transform.LayerZ,
                    transform.Position,
                    bought));
        }

        /// <summary>
        /// Sells one unit of the given inventory stack.
        /// </summary>
        public void Sell(
            EntityInstance entity,
            string itemInstanceId)
        {
            var inventory = entity.GetComponent<InventoryInstance>();
            if (inventory == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.SellMissingInventory,
                    $"Entity {entity.ID} missing InventoryInstance when selling.");

            var item = inventory.Items.FirstOrDefault(i => i.ID == itemInstanceId);
            if (item == null)
                throw new NotFound(
                    ApplicationCode.ItemServiceCode.SellItemNotFound,
                    $"Entity {entity.ID} has no item {itemInstanceId}.");

            if (item.IsEquipped())
                throw new BadRequest(
                    ApplicationCode.ItemServiceCode.SellItemEquipped,
                    $"Item {itemInstanceId} is equipped and can't be sold.");

            var itemDef = GetTradableDefinition(item.DefinitionID);
            var economic = GetEconomic(entity);

            inventoryService.DeductItem(entity, item);
            // Floor so the player never gets more than the reduced price
            economic.AddMoney((int)MathF.Floor(itemDef.TradingConfig!.Price * (1f - Constraint.SELL_PRICE_REDUCTION)));
            eventBus.Publish(new EconomicUpdatedEvent(entity.ID, economic.CurrentMoney));
        }

        private ItemDefinitionDTO GetTradableDefinition(
            string itemDefinitionId)
        {
            var itemDef = cacheProvider.Item.Get(itemDefinitionId);
            if (itemDef == null)
                throw new NotFound(
                    ApplicationCode.ItemServiceCode.TradeItemDefinitionNotFound,
                    $"Item definition {itemDefinitionId} not found.");

            if (itemDef.TradingConfig == null)
                throw new BadRequest(
                    ApplicationCode.ItemServiceCode.TradeItemNotTradable,
                    $"Item definition {itemDefinitionId} has no trading config.");

            return itemDef;
        }

        private static EconomicInstance GetEconomic(
            EntityInstance entity)
        {
            return entity.GetComponent<EconomicInstance>()
                ?? throw new InternalException(
                    ApplicationCode.ItemServiceCode.TradeMissingEconomic,
                    $"Entity {entity.ID} missing EconomicInstance when trading.");
        }
        #endregion

        #region Core Pipeline
        /// <summary>
        /// Orchestrates the decoupled Manifestation and Cost logic.
        /// </summary>
        public void Execute(
            EntityInstance entity,
            ItemUsageActionContext action)
        {
            if (action.ItemDef.Category == ItemCategory.Material)
                return;

            switch (action.Type)
            {
                case ItemUsageAction.Unequip:
                    ExecuteUnequip(entity, action.Slot!.Value);
                    break;

                case ItemUsageAction.Use:
                    bool requiresEnergy = RequiresEnergy(action.ItemDef.Category);
                    if (requiresEnergy && !HasEnoughEnergy(entity))
                        return;

                    // Nothing happened (e.g. placement spot taken): charge no energy and keep the item
                    if (!ExecuteManifestation(entity, action.Item, action.ItemDef, action.TargetVector!))
                        return;

                    if (requiresEnergy)
                        characteristicService.ConsumeItemUsageEnergy(entity, Constraint.ITEM_ENERGY_USAGE_CONSUME);

                    DeductCost(entity, action.Item, action.ItemDef);
                    break;
            }
        }
        #endregion

        #region Private Manifestation Steps (World Changes)
        private bool ExecuteManifestation(
            EntityInstance entity,
            ItemInstance item,
            ItemDefinitionDTO itemDef,
            Vector2 targetVector)
        {
            switch (itemDef.Category)
            {
                case ItemCategory.Equippable:
                    if (itemDef.EquippableConfig != null)
                    {
                        ExecuteEquippable(entity, itemDef.EquippableConfig, item);
                    }
                    break;

                case ItemCategory.Placeable:
                    if (itemDef.PlaceableConfig != null)
                    {
                        return ExecutePlaceable(entity, itemDef.PlaceableConfig, targetVector);
                    }
                    break;

                case ItemCategory.Ranged:
                    if (itemDef.RangedConfig != null)
                    {
                        ExecuteRanged(entity, itemDef.RangedConfig, targetVector);
                    }
                    break;

                case ItemCategory.Melee:
                    if (itemDef.MeleeConfig != null)
                    {
                        ExecuteMelee(entity, itemDef.MeleeConfig, targetVector);
                    }
                    break;

                case ItemCategory.Consumable:
                    if (itemDef.ConsumableConfig != null)
                    {
                        ExecuteConsumable(entity, itemDef.ConsumableConfig);
                    }
                    break;

                case ItemCategory.Material:
                    break;
            }

            return true;
        }

        private void ExecuteEquippable(
            EntityInstance entity,
            EquippableConfigDTO config,
            ItemInstance item)
        {
            var inventory = entity.GetComponent<InventoryInstance>();
            if (inventory == null)
                return;

            var unequippedItem = inventoryService.EquipItem(entity, item, config.Slot);
            if (unequippedItem != null)
                RemoveItemEffects(entity, unequippedItem);

            foreach (var effectId in config.EffectDefinitionIDs)
            {
                var effectDef = cacheProvider.Effect.Get(effectId);
                if (effectDef == null)
                    continue;

                effectService.ApplyEffect(new EffectContext()
                {
                    Target = entity,
                    Source = null,
                    Effect = effectDef,
                });
            }
        }

        private void ExecuteUnequip(
            EntityInstance entity,
            EquipmentSlot slot)
        {
            var unequippedItem = inventoryService.UnequipItem(entity, slot);
            if (unequippedItem != null)
                RemoveItemEffects(entity, unequippedItem);
        }

        private bool ExecutePlaceable(
            EntityInstance entity,
            PlaceableConfigDTO config,
            Vector2 targetVector)
        {
            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.PlaceableMissingTransform,
                    $"Entity {entity.ID} missing TransformInstance when placing object.");

            // Objects can only be placed in the owner's own personal room
            var ownership = entity.GetComponent<OwnershipInstance>();
            if (ownership == null || transform.RoomSpatialID != ownership.PersonalRoomID)
                return false;

            var spawnContext = new WorldEntityCreateContext(
                Guid.NewGuid().ToString(),
                config.EntityDefinitionID,
                transform.RoomSpatialID,
                transform.LayerZ,
                SnapToPlacementGrid(targetVector)
            );

            return entitySpawnService.TrySpawnPlaced(spawnContext);
        }

        // Placed objects always land on the half-tile grid (0.5, 1, 1.5, ...) on both axes
        private static Vector2 SnapToPlacementGrid(
            Vector2 position)
        {
            return new Vector2(
                MathF.Round(position.X / PLACEMENT_GRID_SIZE) * PLACEMENT_GRID_SIZE,
                MathF.Round(position.Y / PLACEMENT_GRID_SIZE) * PLACEMENT_GRID_SIZE);
        }

        private void ExecuteRanged(
            EntityInstance entity,
            RangedConfigDTO config,
            Vector2 targetVector)
        {
            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.RangedMissingTransform,
                    $"Entity {entity.ID} missing TransformInstance for using ranged.");

            var (projectileSpawnPos, finalDirection) = ResolveProjectileSpawn(entity, transform, targetVector, config.EntityDefinitionID);

            var spawnContext = new ProjectileEntityCreateContext(
                Guid.NewGuid().ToString(),
                config.EntityDefinitionID,
                transform.RoomSpatialID,
                transform.LayerZ,
                projectileSpawnPos,
                finalDirection,
                entity.ID
            );

            entitySpawnService.Spawn(spawnContext);
        }

        private void ExecuteMelee(
            EntityInstance entity,
            MeleeConfigDTO config,
            Vector2 targetVector)
        {
            var transform = entity.GetComponent<TransformInstance>();
            if (transform == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.MeleeMissingTransform,
                    $"Entity {entity.ID} missing TransformInstance for using melee.");

            var (projectileSpawnPos, finalDirection) = ResolveProjectileSpawn(entity, transform, targetVector, config.EntityDefinitionID);

            var spawnContext = new ProjectileEntityCreateContext(
                Guid.NewGuid().ToString(),
                config.EntityDefinitionID,
                transform.RoomSpatialID,
                transform.LayerZ,
                projectileSpawnPos,
                finalDirection,
                entity.ID
            );

            entitySpawnService.Spawn(spawnContext);
        }

        private void ExecuteConsumable(
            EntityInstance entity,
            ConsumableConfigDTO config)
        {
            foreach (var effectId in config.EffectDefinitionIDs)
            {
                var effectDef = cacheProvider.Effect.Get(effectId);
                if (effectDef == null)
                    continue;

                effectService.ApplyEffect(new EffectContext()
                {
                    Target = entity,
                    Source = null,
                    Effect = effectDef,
                });
            }
        }
        #endregion

        #region Private Cost Steps (Inventory Mutations)
        private void DeductCost(
            EntityInstance entity,
            ItemInstance item,
            ItemDefinitionDTO itemDef)
        {
            if (itemDef.CostConfig == null || itemDef.CostConfig.Method == ItemConsumptionMethod.None)
            {
                return;
            }

            switch (itemDef.CostConfig.Method)
            {
                case ItemConsumptionMethod.ConsumeStack:
                    inventoryService.DeductItem(entity, item);
                    break;

                case ItemConsumptionMethod.DegradeDurability:
                    inventoryService.DegradeItem(entity, item);
                    break;

                case ItemConsumptionMethod.RemoveEntirely:
                    inventoryService.RemoveItem(entity, item);
                    break;
            }
        }

        private (Vector2 startPos, Vector2 direction) ResolveProjectileSpawn(
            EntityInstance entity,
            TransformInstance transform,
            Vector2 targetVector,
            string projectileDefinitionId)
        {
            var collision = entity.GetComponent<CollisionInstance>();

            // 1. Calculate caster's true collision center (incorporating the collision offset)
            Vector2 casterCenter = transform.Position;
            if (collision != null)
            {
                casterCenter += collision.CollisionOffset;
            }

            Vector2 targetPos = targetVector;

            // 2. Calculate and normalize the projectile direction
            //    (target on the caster's center would normalize to NaN, so fall back to the facing direction)
            Vector2 rawDir = targetPos - casterCenter;
            Vector2 finalDirection = rawDir.LengthSquared() > 0.0001f
                ? Vector2.Normalize(rawDir)
                : FacingToVector(transform.FacingDirection);

            // 3. Put the projectile's collision center on the caster's collision center; collision masks keep a projectile from hitting its own side.
            //    Entity positions are anchors, and a collision center is anchor + offset, so subtract the projectile's own offset
            var projectileCollision = cacheProvider.Collision.GetByEntity(projectileDefinitionId);
            Vector2 projectileOffset = projectileCollision == null
                ? Vector2.Zero
                : new Vector2(projectileCollision.OffsetX, projectileCollision.OffsetY);

            return (casterCenter - projectileOffset, finalDirection);
        }

        private static Vector2 FacingToVector(
            EntityDirection direction)
        {
            return direction switch
            {
                EntityDirection.UP => new Vector2(0, 1),
                EntityDirection.LEFT => new Vector2(-1, 0),
                EntityDirection.RIGHT => new Vector2(1, 0),
                _ => new Vector2(0, -1)
            };
        }

        private void RemoveItemEffects(
            EntityInstance entity,
            ItemInstance item)
        {
            var itemDef = cacheProvider.Item.Get(item.DefinitionID);
            if (itemDef?.EquippableConfig?.EffectDefinitionIDs != null)
            {
                foreach (var effectId in itemDef.EquippableConfig.EffectDefinitionIDs)
                {
                    var effectDef = cacheProvider.Effect.Get(effectId);
                    if (effectDef == null)
                        continue;

                    effectService.RemoveEffect(new EffectContext()
                    {
                        Target = entity,
                        Source = null,
                        Effect = effectDef,
                    });
                }
            }
        }

        private bool RequiresEnergy(
            ItemCategory category)
        {
            return category == ItemCategory.Melee || category == ItemCategory.Ranged;
        }

        private bool HasEnoughEnergy(
            EntityInstance entity)
        {
            var characteristic = entity.GetComponent<CharacteristicInstance>();
            if (characteristic == null)
                return false;

            return characteristic.GetVital(AttributeType.Energy) >= Constraint.ITEM_ENERGY_USAGE_CONSUME;
        }
        #endregion
    }
}