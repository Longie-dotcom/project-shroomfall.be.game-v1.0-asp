using Application.Interface.Realtime.Events.Game;
using Application.Service.MetaService;
using Application.System.Queue;
using Contract.Common;
using Contract.DTO.Definition.MetaDomain;
using Contract.Enum.MetaDomain.Item;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.MetaDomain;
using Moq;
using Xunit;

namespace GameUnitTests
{
    // AI weapons are innate: used by definition id, never in the inventory, no energy/durability cost
    public class InnateItemUse : ItemTestBase
    {
        private readonly ActionInstance action = new();

        public InnateItemUse()
        {
            w.Player.AddComponent(action);
            w.Player.AddComponent(new CharacteristicInstance(Guid.NewGuid(), 0f));
            w.Query.Setup(q => q.GetEntities()).Returns(new[] { w.Player });
            cache.Setup(c => c.Inventory).Returns(Mock.Of<Application.Interface.Cache.EntityDomain.Component.IInventoryCache>());
        }

        private void DefineWeapon(string id, ItemCategory category, float? cooldown = 2.5f) =>
            itemCache.Setup(c => c.Get(id)).Returns(new ItemDefinitionDTO
            {
                Id = id,
                Category = category,
                Cooldown = cooldown,
                ConsumableConfig = new ConsumableConfigDTO(),
                CostConfig = new CostConfigDTO { Method = ItemConsumptionMethod.ConsumeStack },
            });

        private CommandBuffer Tick()
        {
            var buffer = new CommandBuffer();
            items.Tick(0.1f, buffer);
            return buffer;
        }

        [Fact]
        public void UTCID01_N_InnateWeaponNotInInventory_IsUsedAndCooldownKeyedByDefinition()
        {
            DefineWeapon("shroom-spit", ItemCategory.Consumable);
            action.SetItemUseIntent("shroom-spit", new Vector2(1, 0), null, ItemUsageAction.Use, isInnate: true);

            var cmd = Assert.IsType<ItemActionCommand>(Assert.Single(Tick().Commands));
            Assert.True(cmd.Context.IsInnate);
            Assert.Equal("shroom-spit", cmd.Context.Item.DefinitionID);
            Assert.True(action.IsOnCooldown("shroom-spit"));
            Assert.Equal(2.5f, action.ActiveCooldowns["shroom-spit"]); // the item's own cooldown, no reduction
            Assert.Empty(inventory.Items);
            w.Events.Verify(e => e.Publish(It.IsAny<ItemCooldownStartedEvent>()), Times.Never); // AI has no slot to show it
        }

        [Fact]
        public void UTCID05_N_NoCooldownOnDefinition_CanBeUsedAgainRightAway()
        {
            DefineWeapon("shroom-spit", ItemCategory.Consumable, cooldown: null);
            action.SetItemUseIntent("shroom-spit", new Vector2(1, 0), null, ItemUsageAction.Use, isInnate: true);

            Assert.Single(Tick().Commands);
            Assert.False(action.IsOnCooldown("shroom-spit"));
        }

        [Fact]
        public void UTCID06_N_PlayerItemWithCooldown_SendsCooldownStarted()
        {
            DefineWeapon("bow", ItemCategory.Consumable);
            var bow = Give("bow", 1);
            action.SetItemUseIntent(bow.ID, new Vector2(1, 0), null, ItemUsageAction.Use);

            Assert.Single(Tick().Commands);
            w.Events.Verify(e => e.Publish(It.Is<ItemCooldownStartedEvent>(c =>
                c.EntityInstanceID == w.Player.ID && c.ItemInstanceID == bow.ID && c.Duration == 2.5f)), Times.Once);
        }

        [Fact]
        public void UTCID07_N_PlayerItemWithoutCooldown_SendsNothing()
        {
            DefineWeapon("bow", ItemCategory.Consumable, cooldown: null);
            var bow = Give("bow", 1);
            action.SetItemUseIntent(bow.ID, new Vector2(1, 0), null, ItemUsageAction.Use);

            Assert.Single(Tick().Commands);
            w.Events.Verify(e => e.Publish(It.IsAny<ItemCooldownStartedEvent>()), Times.Never);
        }

        [Fact]
        public void UTCID02_A_InnateEquippable_IsRejected()
        {
            DefineWeapon("free-hat", ItemCategory.Equippable);
            action.SetItemUseIntent("free-hat", new Vector2(0, 0), null, ItemUsageAction.Use, isInnate: true);

            Assert.Empty(Tick().Commands);
        }

        [Fact]
        public void UTCID03_A_NonInnateIdNotInInventory_IsRejected()
        {
            DefineWeapon("shroom-spit", ItemCategory.Consumable);
            action.SetItemUseIntent("shroom-spit", new Vector2(1, 0), null, ItemUsageAction.Use);

            Assert.Empty(Tick().Commands);
        }

        [Fact]
        public void UTCID04_N_InnateExecute_ChargesNoCost()
        {
            DefineWeapon("shroom-spit", ItemCategory.Consumable);
            var weapon = new ItemInstance("shroom-spit", "shroom-spit", 1, ItemQuality.Low);

            items.Execute(w.Player, new ItemUsageActionContext(
                weapon, itemCache.Object.Get("shroom-spit")!, ItemUsageAction.Use, new Vector2(1, 0), null, isInnate: true));

            Assert.Equal(1, weapon.Amount); // ConsumeStack would have taken it to 0
            w.Events.Verify(e => e.Publish(It.IsAny<Application.Interface.Realtime.Events.IEvent>()), Times.Never);
        }
    }
}
