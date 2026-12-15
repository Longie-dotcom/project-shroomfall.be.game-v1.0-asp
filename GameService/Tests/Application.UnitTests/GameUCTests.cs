using Application.Feature.Admin.Command;
using Application.Feature.Admin.Handler;
using Application.Feature.Game.Command;
using Application.Feature.Game.Handler;
using Application.Feature.Quest.Command;
using Application.Feature.Quest.Handler;
using Application.Interface.Cache;
using Application.Interface.Cache.MetaDomain;
using Application.Interface.Realtime.Events;
using Application.Interface.Utility;
using Application.Service.EntityService;
using Application.Service.MetaService;
using AutoMapper;
using Contract;
using Contract.Common;
using Contract.DTO.Definition.MetaDomain;
using Contract.DTO.Feature.Admin.Command;
using Contract.DTO.Feature.Game.Command;
using Contract.DTO.Runtime.EntityDomain.Component;
using Contract.DTO.Runtime.MetaDomain;
using Contract.Enum.MetaDomain.Item;
using Contract.Enum.MetaDomain.Quest;
using Contract.Enum.NotificationDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Runtime.MetaDomain;
using Moq;
using Xunit;

namespace GameUnitTests
{
    public class UC35_Move
    {
        private readonly World w = new();
        private readonly TransformInstance transform = new("room-1", 0, new Vector2(0, 0));
        private MoveHandler Sut => new(w.Context, w.Sessions.Object);

        public UC35_Move() => w.Player.AddComponent(transform);

        private Task Move(float x, float y, string user = "u1") => Sut.Handle(new MoveCommand(user, new MoveDTO { X = x, Y = y }));

        [Fact]
        public async Task UTCID01_N_MoveRight_SetsRunIntent()
        {
            await Move(1, 0);
            Assert.True(transform.WantsToMove);
            Assert.Equal(1f, transform.MovementVector.X, 3);
            Assert.Equal(0f, transform.MovementVector.Y, 3);
        }

        [Fact]
        public async Task UTCID02_N_MoveUp_SetsRunIntent()
        {
            await Move(0, -1);
            Assert.True(transform.WantsToMove);
            Assert.Equal(-1f, transform.MovementVector.Y, 3);
        }

        [Fact]
        public async Task UTCID03_B_ZeroInput_StopsMoving()
        {
            await Move(1, 0);
            await Move(0, 0);
            Assert.False(transform.WantsToMove);
        }

        [Fact]
        public async Task UTCID04_B_LargeInput_IsNormalized()
        {
            await Move(30, 40);
            Assert.Equal(0.6f, transform.MovementVector.X, 3);
            Assert.Equal(0.8f, transform.MovementVector.Y, 3);
        }

        [Fact]
        public async Task UTCID05_A_NoSession_ThrowsUnauthorized()
        {
            await Assert.ThrowsAsync<Unauthorized>(() => Move(1, 0, "ghost"));
        }

        [Fact]
        public async Task UTCID06_A_PlayerWithoutTransform_ThrowsInternalException()
        {
            w.Sessions.Setup(s => s.Get("u2")).Returns("p2");
            w.Query.Setup(q => q.GetEntity("p2")).Returns(new EntityInstance("p2", "player-def"));
            await Assert.ThrowsAsync<InternalException>(() => Move(1, 0, "u2"));
        }
    }

    public class UC26_UpdateAppearance
    {
        private readonly World w = new();
        private readonly AppearanceInstance appearance = new(Guid.NewGuid(), "skin-default", new HSV(0, 0, 1));
        private readonly Mock<IMapper> mapper = new();
        private UpdateAppearanceHandler Sut => new(mapper.Object, w.Context, w.Sessions.Object, w.Events.Object);

        public UC26_UpdateAppearance()
        {
            w.Player.AddComponent(appearance);
            w.Player.AddComponent(new TransformInstance("room-1", 0, new Vector2(0, 0)));
            mapper.Setup(m => m.Map<AppearanceInstanceDTO>(It.IsAny<object>())).Returns(new AppearanceInstanceDTO());
        }

        private Task Update(string user = "u1") => Sut.Handle(new UpdateAppearanceCommand(user, new UpdatePlayerAppearanceDTO { SkinColor = new HSV(0.5f, 0.4f, 0.9f) }));

        [Fact]
        public async Task UTCID01_N_NewColor_KeepsDefaultSkinAndBroadcasts()
        {
            await Update();
            Assert.Equal("skin-default", appearance.SkinID);
            Assert.Equal(0.5f, appearance.SkinColor.H);
            w.Events.Verify(e => e.Publish(It.IsAny<IEvent>()), Times.Once);
        }

        [Fact]
        public async Task UTCID05_N_Layers_AreStoredAndEmptyMeansNone()
        {
            await Sut.Handle(new UpdateAppearanceCommand("u1", new UpdatePlayerAppearanceDTO
            {
                SkinColor = new HSV(0, 0, 1),
                HairID = " hair-bob ", ShirtID = "shirt-red", PantID = null!, ShoeID = "", AccessoryID = "hat-cap"
            }));
            Assert.Equal("hair-bob", appearance.HairID);
            Assert.Equal("shirt-red", appearance.ShirtID);
            Assert.Equal("", appearance.PantID);
            Assert.Equal("", appearance.ShoeID);
            Assert.Equal("hat-cap", appearance.AccessoryID);
        }

        [Fact]
        public async Task UTCID06_A_LayerIdTooLong_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Sut.Handle(new UpdateAppearanceCommand("u1", new UpdatePlayerAppearanceDTO
            {
                ShirtID = new string('x', Contract.Constraint.MAX_APPEARANCE_LAYER_ID_LENGTH + 1)
            })));
            Assert.Equal("", appearance.ShirtID);
            w.Events.Verify(e => e.Publish(It.IsAny<IEvent>()), Times.Never);
        }

        [Fact]
        public async Task UTCID02_A_NoSession_ThrowsUnauthorized()
        {
            await Assert.ThrowsAsync<Unauthorized>(() => Update("ghost"));
            w.Events.Verify(e => e.Publish(It.IsAny<IEvent>()), Times.Never);
        }

        [Fact]
        public async Task UTCID03_A_PlayerWithoutAppearance_ThrowsInternalException()
        {
            w.Sessions.Setup(s => s.Get("u2")).Returns("p2");
            w.Query.Setup(q => q.GetEntity("p2")).Returns(new EntityInstance("p2", "player-def"));
            await Assert.ThrowsAsync<InternalException>(() => Update("u2"));
        }

        [Fact]
        public async Task UTCID04_A_SessionWithoutPlayerInstance_ThrowsInternalException()
        {
            w.Sessions.Setup(s => s.Get("u3")).Returns("p-missing");
            await Assert.ThrowsAsync<InternalException>(() => Update("u3"));
        }
    }

    // ItemService built with the real InventoryService; spawning is not needed by the paths under test
    public abstract class ItemTestBase
    {
        protected readonly World w = new();
        protected readonly Mock<ICacheProvider> cache = new();
        protected readonly Mock<IItemCache> itemCache = new();
        protected readonly EconomicInstance wallet = new(500);
        protected readonly InventoryInstance inventory = new(Guid.NewGuid(), new List<ItemInstance>());
        protected readonly ItemService items;

        protected ItemTestBase()
        {
            cache.Setup(c => c.Item).Returns(itemCache.Object);
            items = new ItemService(w.Context, cache.Object, null!, null!, new InventoryService(cache.Object, w.Events.Object), null!, w.Events.Object);
            w.Player.AddComponent(wallet);
            w.Player.AddComponent(inventory);
            w.Player.AddComponent(new TransformInstance("room-1", 0, new Vector2(0, 0)));
        }

        protected void Define(string id, int? price = null, params (string mat, int qty)[] recipe)
        {
            itemCache.Setup(c => c.Get(id)).Returns(new ItemDefinitionDTO
            {
                Id = id,
                TradingConfig = price == null ? null : new TradingConfigDTO { Price = price.Value },
                RequiredMaterials = recipe.Select(r => new RequiredMaterialDTO { MaterialItemDefinitionID = r.mat, Quantity = r.qty }).ToList()
            });
        }

        protected ItemInstance Give(string defId, int amount, EquipmentSlot? equipped = null)
        {
            var item = new ItemInstance(Guid.NewGuid().ToString(), defId, amount, ItemQuality.Low, null, equipped);
            inventory.Items.Add(item);
            return item;
        }
    }

    public class UC43_SellItem : ItemTestBase
    {
        private SellItemHandler Sut => new(w.Context, w.Sessions.Object, items);
        private Task Sell(string itemId, string user = "u1") => Sut.Handle(new SellItemCommand(user, new SellItemDTO { ItemInstanceID = itemId }));

        [Fact]
        public async Task UTCID01_N_SellStackOfThree_EarnsReducedPriceAndKeepsTwo()
        {
            Define("mushroom-cap", price: 100);
            var stack = Give("mushroom-cap", 3);
            await Sell(stack.ID);
            Assert.Equal(595, wallet.CurrentMoney); // 100 * (1 - 5%) = 95
            Assert.Equal(2, stack.Amount);
        }

        [Fact]
        public async Task UTCID02_N_SellLastUnit_RemovesItemFromInventory()
        {
            Define("mushroom-cap", price: 100);
            var single = Give("mushroom-cap", 1);
            await Sell(single.ID);
            Assert.DoesNotContain(single, inventory.Items);
        }

        [Fact]
        public async Task UTCID03_B_PriceNine_RoundsEarningDown()
        {
            Define("pebble", price: 9);
            await Sell(Give("pebble", 1).ID);
            Assert.Equal(508, wallet.CurrentMoney); // floor(9 * 0.95) = 8
        }

        [Fact]
        public async Task UTCID04_A_EquippedItem_ThrowsBadRequest()
        {
            Define("cap", price: 100);
            var worn = Give("cap", 1, EquipmentSlot.Head);
            await Assert.ThrowsAsync<BadRequest>(() => Sell(worn.ID));
            Assert.Equal(500, wallet.CurrentMoney);
        }

        [Fact]
        public async Task UTCID05_A_ItemNotOwned_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFound>(() => Sell("missing-item"));
        }

        [Fact]
        public async Task UTCID06_A_ItemNotTradable_ThrowsBadRequest()
        {
            Define("quest-key");
            await Assert.ThrowsAsync<BadRequest>(() => Sell(Give("quest-key", 1).ID));
        }

        [Fact]
        public async Task UTCID07_A_NoSession_ThrowsUnauthorized()
        {
            await Assert.ThrowsAsync<Unauthorized>(() => Sell("any", "ghost"));
        }
    }

    // Successful buys spawn the item into the world (full entity pipeline): only the checks before spawning are unit-tested
    public class UC34_BuyItem : ItemTestBase
    {
        private BuyItemHandler Sut => new(w.Context, w.Sessions.Object, items);
        private Task Buy(string defId, string user = "u1") => Sut.Handle(new BuyItemCommand(user, new BuyItemDTO { ItemDefinitionID = defId }));

        [Fact]
        public async Task UTCID01_A_NotEnoughMoney_ThrowsBadRequest()
        {
            Define("golden-axe", price: 501);
            await Assert.ThrowsAsync<BadRequest>(() => Buy("golden-axe"));
            Assert.Equal(500, wallet.CurrentMoney);
        }

        [Fact]
        public async Task UTCID02_A_UnknownItem_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFound>(() => Buy("no-such-item"));
        }

        [Fact]
        public async Task UTCID03_A_ItemNotSoldByNpc_ThrowsBadRequest()
        {
            Define("quest-key");
            await Assert.ThrowsAsync<BadRequest>(() => Buy("quest-key"));
        }

        [Fact]
        public async Task UTCID04_A_NoSession_ThrowsUnauthorized()
        {
            await Assert.ThrowsAsync<Unauthorized>(() => Buy("golden-axe", "ghost"));
        }

        [Fact]
        public async Task UTCID05_A_SessionWithoutPlayerInstance_ThrowsBadRequest()
        {
            w.Sessions.Setup(s => s.Get("u3")).Returns("p-missing");
            await Assert.ThrowsAsync<BadRequest>(() => Buy("golden-axe", "u3"));
        }
    }

    // Successful crafts spawn the result into the world: only the recipe checks before spawning are unit-tested
    public class UC44_CraftItem : ItemTestBase
    {
        private CraftItemHandler Sut => new(w.Context, w.Sessions.Object, items);
        private Task Craft(string defId, string user = "u1") => Sut.Handle(new CraftItemCommand(user, new CraftItemDTO { ItemDefinitionID = defId }));

        [Fact]
        public async Task UTCID01_B_OneMaterialShort_ThrowsBadRequestAndConsumesNothing()
        {
            Define("red-stew", recipe: ("mushroom-cap", 3));
            var caps = Give("mushroom-cap", 2);
            await Assert.ThrowsAsync<BadRequest>(() => Craft("red-stew"));
            Assert.Equal(2, caps.Amount);
        }

        [Fact]
        public async Task UTCID02_A_EquippedMaterialNotCounted_ThrowsBadRequest()
        {
            Define("cap-plus", recipe: ("cap", 1));
            Give("cap", 1, EquipmentSlot.Head);
            await Assert.ThrowsAsync<BadRequest>(() => Craft("cap-plus"));
        }

        [Fact]
        public async Task UTCID03_A_SecondMaterialMissing_ConsumesNothing()
        {
            Define("red-stew", recipe: new[] { ("mushroom-cap", 1), ("water", 1) });
            var caps = Give("mushroom-cap", 5);
            await Assert.ThrowsAsync<BadRequest>(() => Craft("red-stew"));
            Assert.Equal(5, caps.Amount);
        }

        [Fact]
        public async Task UTCID04_A_ItemWithoutRecipe_ThrowsBadRequest()
        {
            Define("pebble");
            await Assert.ThrowsAsync<BadRequest>(() => Craft("pebble"));
        }

        [Fact]
        public async Task UTCID05_A_UnknownItem_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFound>(() => Craft("no-such-item"));
        }

        [Fact]
        public async Task UTCID06_A_NoSession_ThrowsUnauthorized()
        {
            await Assert.ThrowsAsync<Unauthorized>(() => Craft("red-stew", "ghost"));
        }
    }

    // Splitting one unit off a stack spawns it into the world: only the single-item and refusal paths are unit-tested
    public class UC45_UpgradeItem : ItemTestBase
    {
        private UpgradeItemHandler Sut => new(w.Context, w.Sessions.Object, items);
        private Task Upgrade(string itemId, string user = "u1") => Sut.Handle(new UpgradeItemCommand(user, new UpgradeItemDTO { ItemInstanceID = itemId }));

        private void DefineUpgradable(string id, int price, params (string mat, int qty)[] materials)
            => DefineUpgradable(id, price, null, materials);

        private void DefineUpgradable(string id, int price, int? maxDurability, params (string mat, int qty)[] materials)
        {
            itemCache.Setup(c => c.Get(id)).Returns(new ItemDefinitionDTO
            {
                Id = id,
                MaxDurability = maxDurability,
                UpgradeConfig = new UpgradeConfigDTO
                {
                    Steps = { new UpgradeStepDTO
                    {
                        From = ItemQuality.Low,
                        Price = price,
                        Materials = materials.Select(m => new RequiredMaterialDTO { MaterialItemDefinitionID = m.mat, Quantity = m.qty }).ToList()
                    } }
                }
            });
        }

        [Fact]
        public async Task UTCID01_N_SingleItem_RaisesQualityAndPays()
        {
            DefineUpgradable("bow", 100, ("ore", 2));
            var bow = Give("bow", 1);
            var ore = Give("ore", 3);
            await Upgrade(bow.ID);
            Assert.Equal(ItemQuality.Medium, bow.Quality);
            Assert.Equal(400, wallet.CurrentMoney);
            Assert.Equal(1, ore.Amount);
        }

        [Fact]
        public async Task UTCID01b_N_WornItem_RepairedToFullDurability()
        {
            DefineUpgradable("bow", 0, 10);
            var bow = new ItemInstance(Guid.NewGuid().ToString(), "bow", 1, ItemQuality.Low, 3);
            inventory.Items.Add(bow);
            await Upgrade(bow.ID);
            Assert.Equal(10, bow.Durability);
        }

        [Fact]
        public async Task UTCID02_B_NotEnoughMoney_ConsumesNothing()
        {
            DefineUpgradable("bow", 600, ("ore", 1));
            var bow = Give("bow", 1);
            var ore = Give("ore", 1);
            await Assert.ThrowsAsync<BadRequest>(() => Upgrade(bow.ID));
            Assert.Equal(ItemQuality.Low, bow.Quality);
            Assert.Equal(1, ore.Amount);
            Assert.Equal(500, wallet.CurrentMoney);
        }

        [Fact]
        public async Task UTCID03_B_NotEnoughMaterials_KeepsMoney()
        {
            DefineUpgradable("bow", 100, ("ore", 2));
            var bow = Give("bow", 1);
            Give("ore", 1);
            await Assert.ThrowsAsync<BadRequest>(() => Upgrade(bow.ID));
            Assert.Equal(500, wallet.CurrentMoney);
        }

        [Fact]
        public async Task UTCID04_A_NoStepForQuality_ThrowsBadRequest()
        {
            DefineUpgradable("bow", 100);
            var bow = Give("bow", 1);
            bow.SetQuality(ItemQuality.High);
            await Assert.ThrowsAsync<BadRequest>(() => Upgrade(bow.ID));
        }

        [Fact]
        public async Task UTCID05_A_Equipped_ThrowsBadRequest()
        {
            DefineUpgradable("helmet", 0);
            var helmet = Give("helmet", 1, EquipmentSlot.Head);
            await Assert.ThrowsAsync<BadRequest>(() => Upgrade(helmet.ID));
        }

        [Fact]
        public async Task UTCID06_A_UnknownItem_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<NotFound>(() => Upgrade("no-such-item"));
        }
    }

    public class UC50_CreateQuest
    {
        private readonly QuestService quests = new(null!, new Mock<IEventBus>().Object);
        private CreateQuestHandler Sut => new(quests);

        private static QuestInstanceDTO Identification(string? clientId = null) => new()
        {
            Id = clientId,
            Type = QuestType.Identification,
            CreatedAt = DateTime.UtcNow,
            ExpiredAt = DateTime.UtcNow.AddHours(1),
            IdentificationConfig = new IdentificationQuestConfig { RequiredDefeatCount = 3, TargetMushroomDefinitionId = "shroom-red" }
        };

        [Fact]
        public async Task UTCID01_N_ValidQuest_IsStoredAndQueryable()
        {
            var dto = Identification();
            await Sut.Handle(new CreateQuestCommand("gm1", dto));
            Assert.NotNull(quests.GetQuest(dto.Id!));
        }

        [Fact]
        public async Task UTCID02_N_ClientSuppliedId_IsReplacedByServerId()
        {
            var dto = Identification("my-own-id");
            await Sut.Handle(new CreateQuestCommand("gm1", dto));
            Assert.NotEqual("my-own-id", dto.Id);
            Assert.Null(quests.GetQuest("my-own-id"));
        }

        [Fact]
        public async Task UTCID03_N_TwoQuests_GetDistinctIds()
        {
            var a = Identification(); var b = Identification();
            await Sut.Handle(new CreateQuestCommand("gm1", a));
            await Sut.Handle(new CreateQuestCommand("gm1", b));
            Assert.NotEqual(a.Id, b.Id);
        }
    }

    public class UC20_FetchNotifications
    {
        private readonly Mock<INotificationQueue> queue = new();
        private FetchNotificationsHandler Sut => new(queue.Object);

        [Fact]
        public async Task UTCID01_N_QueuedNotifications_AreReturned()
        {
            queue.Setup(q => q.GetAll()).Returns(new List<NotificationDTO> { new() { Id = "n1" }, new() { Id = "n2" } });
            var list = await Sut.Handle(new FetchNotificationsCommand("u1"));
            Assert.Equal(new[] { "n1", "n2" }, list.Select(n => n.Id));
        }

        [Fact]
        public async Task UTCID02_B_EmptyQueue_ReturnsEmptyList()
        {
            queue.Setup(q => q.GetAll()).Returns(new List<NotificationDTO>());
            Assert.Empty(await Sut.Handle(new FetchNotificationsCommand("u1")));
        }
    }

    public class UC23_PublishNotification
    {
        private readonly Mock<INotificationQueue> queue = new();
        private readonly Mock<IEventBus> events = new();
        private PushNotificationHandler Sut => new(queue.Object, events.Object);

        private static LocaleNotificationDTO Text(params (string key, string value)[] entries)
            => new() { Entries = entries.Select(e => new LocaleNotificationEntryDTO { Key = e.key, Value = e.value }).ToList() };

        private Task<NotificationDTO> Push(LocaleNotificationDTO message, LocaleNotificationDTO? objective = null)
            => Sut.Handle(new PushNotificationCommand("admin", new NotificationDTO
            {
                Id = "client-id",
                Type = NotificationType.Maintenance,
                Objective = objective ?? Text(("en", "Server maintenance")),
                Message = message
            }));

        [Fact]
        public async Task UTCID01_N_ValidNotification_QueuedAndBroadcastWithServerId()
        {
            var sent = await Push(Text(("en", "  Back at 10 PM  "), ("vi", "Tro lai luc 22h")));
            Assert.NotEqual("client-id", sent.Id);
            Assert.Equal("Back at 10 PM", sent.Message.Entries[0].Value);
            queue.Verify(q => q.Enqueue(sent), Times.Once);
            events.Verify(e => e.Publish(It.IsAny<IEvent>()), Times.Once);
        }

        [Fact]
        public async Task UTCID02_B_Message500Chars_IsAccepted()
        {
            await Push(Text(("en", new string('a', Constraint.NOTIFICATION_MESSAGE_MAX_LENGTH))));
            queue.Verify(q => q.Enqueue(It.IsAny<NotificationDTO>()), Times.Once);
        }

        [Fact]
        public async Task UTCID03_B_Message501Chars_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Push(Text(("en", new string('a', Constraint.NOTIFICATION_MESSAGE_MAX_LENGTH + 1)))));
            queue.Verify(q => q.Enqueue(It.IsAny<NotificationDTO>()), Times.Never);
        }

        [Fact]
        public async Task UTCID04_B_Objective201Chars_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Push(Text(("en", "ok")), Text(("en", new string('a', Constraint.NOTIFICATION_OBJECTIVE_MAX_LENGTH + 1)))));
        }

        [Fact]
        public async Task UTCID05_A_NoLocales_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Push(Text()));
        }

        [Fact]
        public async Task UTCID06_A_DuplicateLocaleKey_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Push(Text(("en", "a"), ("en", "b"))));
        }

        [Fact]
        public async Task UTCID07_A_BlankValue_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Push(Text(("en", "   "))));
        }
    }
}
