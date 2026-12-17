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
        // Innate items are not in the inventory: no energy, no durability/stack cost
        public bool IsInnate { get; }

        public ItemUsageActionContext(
            ItemInstance item,
            ItemDefinitionDTO itemDef,
            ItemUsageAction type,
            Vector2? targetVector = null,
            EquipmentSlot? slot = null,
            bool isInnate = false)
        {
            Item = item;
            ItemDef = itemDef;
            Type = type;
            TargetVector = targetVector;
            Slot = slot;
            IsInnate = isInnate;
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
                    var item = actionState.PendingIsInnate
                        ? CreateInnateItem(actionState.PendingItemUseID)
                        : entity.GetComponent<InventoryInstance>()?.Items.FirstOrDefault(i => i.ID == actionState.PendingItemUseID);

                    // If the item isn't in their inventory, clear the intent and jump to the next entity
                    if (item == null)
                    {
                        actionState.ClearItemUseIntent();
                        continue;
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
                        continue;
                    }

                    // Create the correct usage action object based on the enum intent and available data
                    ItemUsageActionContext context = new ItemUsageActionContext(
                        item,
                        itemDef,
                        actionState.ItemUsageAction,
                        actionState.PendingTargetPosition,
                        actionState.PendingUnequippedSlot,
                        actionState.PendingIsInnate);

                    // Enqueue the command with the typed action object
                    commandBuffer.Commands.Enqueue(new ItemActionCommand(
                        entity.ID,
                        context));

                    // No cooldown on the definition means the item can be used again right away
                    if (itemDef.Cooldown is float cooldown)
                    {
                        var cdr = characteristic.GetCore(AttributeType.CooldownReduction); // e.g., 0.20 for 20% reduction
                        float duration = MathF.Max(0f, cooldown * (1f - cdr));
                        actionState.ApplyCooldown(item.ID, duration);

                        // Innate (AI) weapons have no slot to show it on
                        if (!actionState.PendingIsInnate && duration > 0f)
                            eventBus.Publish(new ItemCooldownStartedEvent(entity.ID, item.ID, duration));
                    }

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

            // 1. Validate every material first so nothing is consumed on a failed craft
            EnsureMaterials(entity, inventory, itemDef.RequiredMaterials, ApplicationCode.ItemServiceCode.CraftNotEnoughMaterials);

            // 2. Consume materials
            ConsumeMaterials(entity, inventory, itemDef.RequiredMaterials);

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

        #region Upgrading
        public void Upgrade(
            EntityInstance entity,
            string itemInstanceId)
        {
            var inventory = entity.GetComponent<InventoryInstance>()
                ?? throw new InternalException(
                    ApplicationCode.ItemServiceCode.UpgradeMissingInventory,
                    $"Entity {entity.ID} missing InventoryInstance when upgrading.");

            var item = inventory.Items.FirstOrDefault(i => i.ID == itemInstanceId)
                ?? throw new NotFound(
                    ApplicationCode.ItemServiceCode.UpgradeItemNotFound,
                    $"Entity {entity.ID} has no item {itemInstanceId}.");

            // Equipped effects were applied at the old quality; upgrading in place would leave them stale
            if (item.IsEquipped())
                throw new BadRequest(
                    ApplicationCode.ItemServiceCode.UpgradeItemEquipped,
                    $"Item {itemInstanceId} is equipped and can't be upgraded.");

            var itemDef = cacheProvider.Item.Get(item.DefinitionID);
            var step = itemDef?.UpgradeConfig?.Steps
                .FirstOrDefault(s => s.From == item.Quality)
                ?? throw new BadRequest(
                    ApplicationCode.ItemServiceCode.UpgradeItemNotUpgradable,
                    $"Item {item.DefinitionID} has no upgrade from {item.Quality}.");

            var economic = GetEconomic(entity);

            // Validate everything before consuming anything
            if (economic.CurrentMoney < step.Price)
                throw new BadRequest(
                    ApplicationCode.ItemServiceCode.UpgradeNotEnoughMoney,
                    $"Entity {entity.ID} needs {step.Price}, has {economic.CurrentMoney}.");

            EnsureMaterials(entity, inventory, step.Materials, ApplicationCode.ItemServiceCode.UpgradeNotEnoughMaterials);

            var transform = entity.GetComponent<TransformInstance>();
            if (item.Amount > 1 && transform == null)
                throw new InternalException(
                    ApplicationCode.ItemServiceCode.UpgradeMissingTransform,
                    $"Entity {entity.ID} missing TransformInstance when upgrading from a stack.");

            ConsumeMaterials(entity, inventory, step.Materials);
            economic.TrySpendMoney(step.Price);
            eventBus.Publish(new EconomicUpdatedEvent(entity.ID, economic.CurrentMoney));

            var nextQuality = (ItemQuality)((int)item.Quality + 1);

            // Upgrading also repairs: durability goes back to full (stays null for items without durability)
            var fullDurability = itemDef!.MaxDurability;

            if (item.Amount == 1)
            {
                item.SetQuality(nextQuality);
                item.SetDurability(fullDurability);
                eventBus.Publish(new InventoryItemChangedEvent(entity.ID, item, ItemInventorySyncEvent.Updated));
                return;
            }

            // Stacks only hold one quality: split one unit off and drop it at the entity's position, same as crafting
            inventoryService.DeductItem(entity, item);

            var upgraded = new ItemInstance(
                Guid.NewGuid().ToString(),
                item.DefinitionID,
                1,
                nextQuality,
                fullDurability);

            entitySpawnService.Spawn(
                new WorldItemCreateContext(
                    Guid.NewGuid().ToString(),
                    transform!.RoomSpatialID,
                    transform.LayerZ,
                    transform.Position,
                    upgraded));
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
        #endregion

        #region Core Pipeline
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
                    if (!CanUseItemType(entity, action.ItemDef.Type))
                        return;

                    if (action.IsInnate)
                    {
                        ExecuteManifestation(entity, action.Item, action.ItemDef, action.TargetVector!);
                        return;
                    }

                    float energyCost = action.ItemDef.EnergyConsume ?? 0f;
                    if (!HasEnoughEnergy(entity, energyCost))
                        return;

                    // Nothing happened (e.g. placement spot taken): charge no energy and keep the item
                    if (!ExecuteManifestation(entity, action.Item, action.ItemDef, action.TargetVector!))
                        return;

                    characteristicService.ConsumeItemUsageEnergy(entity, energyCost);

                    DeductCost(entity, action.Item, action.ItemDef);
                    break;
            }
        }

        // A throwaway instance keyed by the definition id (so cooldowns track per weapon); only effect-only categories,
        // since equipping or placing an item the entity doesn't own would touch its inventory/world for free
        private ItemInstance? CreateInnateItem(
            string? itemDefinitionId)
        {
            var itemDef = string.IsNullOrEmpty(itemDefinitionId) ? null : cacheProvider.Item.Get(itemDefinitionId);
            if (itemDef == null || itemDef.Category is not (ItemCategory.Melee or ItemCategory.Ranged or ItemCategory.Consumable))
                return null;

            return new ItemInstance(itemDef.Id, itemDef.Id, 1, ItemQuality.Low);
        }

        // Player class restriction: an empty AllowedItemTypes list allows every type
        private bool CanUseItemType(
            EntityInstance entity,
            ItemType type)
        {
            var allowed = cacheProvider.Inventory.GetByEntity(entity.DefinitionID)?.AllowedItemTypes;
            return allowed == null || allowed.Count == 0 || allowed.Contains(type);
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
                        ExecuteRanged(entity, itemDef.RangedConfig, targetVector, Constraint.QualityMultiplier(item.Quality));
                    }
                    break;

                case ItemCategory.Melee:
                    if (itemDef.MeleeConfig != null)
                    {
                        ExecuteMelee(entity, itemDef.MeleeConfig, targetVector, Constraint.QualityMultiplier(item.Quality));
                    }
                    break;

                case ItemCategory.Consumable:
                    if (itemDef.ConsumableConfig != null)
                    {
                        ExecuteConsumable(entity, itemDef.ConsumableConfig, Constraint.QualityMultiplier(item.Quality));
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
                    Multiplier = Constraint.QualityMultiplier(item.Quality),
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
            Vector2 targetVector,
            float multiplier)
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
            )
            {
                Multiplier = multiplier
            };

            entitySpawnService.Spawn(spawnContext);
        }

        private void ExecuteMelee(
            EntityInstance entity,
            MeleeConfigDTO config,
            Vector2 targetVector,
            float multiplier)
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
            )
            {
                Multiplier = multiplier
            };

            entitySpawnService.Spawn(spawnContext);
        }

        private void ExecuteConsumable(
            EntityInstance entity,
            ConsumableConfigDTO config,
            float multiplier)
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
                    Multiplier = multiplier,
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

        private bool HasEnoughEnergy(
            EntityInstance entity,
            float energyCost)
        {
            if (energyCost <= 0f)
                return true;

            var characteristic = entity.GetComponent<CharacteristicInstance>();
            if (characteristic == null)
                return false;

            return characteristic.GetVital(AttributeType.Energy) >= energyCost;
        }

        private static void EnsureMaterials(
            EntityInstance entity,
            InventoryInstance inventory,
            List<RequiredMaterialDTO> materials,
            string notEnoughCode)
        {
            foreach (var material in materials)
            {
                int owned = inventory.Items
                    .Where(i => i.DefinitionID == material.MaterialItemDefinitionID && !i.IsEquipped())
                    .Sum(i => i.Amount);

                if (owned < material.Quantity)
                    throw new BadRequest(
                        notEnoughCode,
                        $"Entity {entity.ID} needs {material.Quantity} of {material.MaterialItemDefinitionID}, has {owned}.");
            }
        }

        private void ConsumeMaterials(
            EntityInstance entity,
            InventoryInstance inventory,
            List<RequiredMaterialDTO> materials)
        {
            foreach (var material in materials)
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
    }
}