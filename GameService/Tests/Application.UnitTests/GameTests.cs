using Application.Feature.Game.Command;
using Application.Feature.Game.Handler;
using Application.Feature.Payment.Command;
using Application.Feature.Payment.Handler;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Managers;
using Application.Interface.Repository;
using Application.Interface.Repository.Base;
using Application.Interface.Utility;
using Application.Service.MetaService;
using Application.Service.WorldService;
using Application.Service.WorldService.Persistence;
using AutoMapper;
using Contract;
using Contract.DTO.Feature.Game.Command;
using Contract.DTO.Feature.Quest.Command;
using Contract.DTO.Runtime.MetaDomain;
using Contract.Enum.EntityDomain;
using Contract.Enum.MetaDomain.Quest;
using Domain.Abstraction.World;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Snapshot.EntityDomain;
using Domain.Snapshot.PaymentDomain;
using Moq;
using Xunit;

namespace GameUnitTests
{
    // Shared world: one player entity "p1" owned by user "u1"
    public class World
    {
        public Mock<IWorldQuery> Query { get; } = new();
        public Mock<ISessionManager> Sessions { get; } = new();
        public Mock<IEventBus> Events { get; } = new();
        public WorldContext Context { get; }
        public EntityInstance Player { get; } = new("p1", "player-def");

        public World()
        {
            Context = new WorldContext(Mock.Of<ITelemetryQueue>(), Query.Object, Mock.Of<IEntityCommand>(), Mock.Of<IRoomCommand>());
            Query.Setup(q => q.GetEntity("p1")).Returns(Player);
            Sessions.Setup(s => s.Get("u1")).Returns("p1");
        }
    }

    public class UC45_CreditCurrency
    {
        private readonly World w = new();
        private readonly Mock<IUnitOfWork> uow = new();
        private readonly Mock<ICurrencyCreditLogRepository> logs = new();
        private readonly Mock<IEntitySnapshotRepository> snapshots = new();
        private readonly EconomicInstance economic = new(50);
        // The factory is only used for loading, never by SaveManyAsync
        private CreditCurrencyHandler Sut => new(uow.Object, w.Context, w.Sessions.Object, w.Events.Object,
            new EntityPersistence(Mock.Of<IMapper>(), uow.Object, null!),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<CreditCurrencyHandler>.Instance);

        public UC45_CreditCurrency()
        {
            uow.Setup(u => u.GetRepository<ICurrencyCreditLogRepository>()).Returns(logs.Object);
            uow.Setup(u => u.GetRepository<IEntitySnapshotRepository>()).Returns(snapshots.Object);
            w.Player.AddComponent(economic);
        }

        [Fact]
        public async Task UTCID01_N_ValidCredit_AddsMoneyAndLogs()
        {
            var duplicate = await Sut.Handle(new CreditCurrencyCommand(10, "u1", 100));
            Assert.False(duplicate);
            Assert.Equal(150, economic.CurrentMoney);
            logs.Verify(l => l.AddAsync(It.Is<CurrencyCreditLog>(c => c.ID == "u1_10" && c.Amount == 100 && c.PlayerInstanceID == "p1")), Times.Once);
            w.Events.Verify(e => e.Publish(It.IsAny<IEvent>()), Times.Once);
            snapshots.Verify(r => r.UpdateManyAsync(It.IsAny<IEnumerable<EntitySnapshot>>()), Times.Once);
        }

        [Fact]
        public async Task UTCID02_N_DuplicateTransaction_ReturnsTrueWithoutCredit()
        {
            logs.Setup(l => l.GetByIdAsync("u1_10")).ReturnsAsync(new CurrencyCreditLog { ID = "u1_10" });
            Assert.True(await Sut.Handle(new CreditCurrencyCommand(10, "u1", 100)));
            Assert.Equal(50, economic.CurrentMoney);
            snapshots.Verify(r => r.UpdateManyAsync(It.IsAny<IEnumerable<EntitySnapshot>>()), Times.Never);
        }

        [Fact]
        public async Task UTCID02b_N_SameTransactionNumberOtherUser_StillCredits()
        {
            // Old log from another account (or the pre-fix key format) reusing transaction number 10
            logs.Setup(l => l.GetByIdAsync("other-user_10")).ReturnsAsync(new CurrencyCreditLog { ID = "other-user_10" });
            logs.Setup(l => l.GetByIdAsync("10")).ReturnsAsync(new CurrencyCreditLog { ID = "10" });

            Assert.False(await Sut.Handle(new CreditCurrencyCommand(10, "u1", 100)));
            Assert.Equal(150, economic.CurrentMoney);
        }

        [Fact]
        public async Task UTCID03_B_ZeroAmount_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Sut.Handle(new CreditCurrencyCommand(10, "u1", 0)));
        }

        [Fact]
        public async Task UTCID04_A_NegativeAmount_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Sut.Handle(new CreditCurrencyCommand(10, "u1", -100)));
        }

        [Fact]
        public async Task UTCID05_A_UserHasNoSession_ThrowsBadRequest()
        {
            await Assert.ThrowsAsync<BadRequest>(() => Sut.Handle(new CreditCurrencyCommand(10, "offline-user", 100)));
            logs.Verify(l => l.AddAsync(It.IsAny<CurrencyCreditLog>()), Times.Never);
        }

        [Fact]
        public async Task UTCID06_A_PlayerInstanceMissing_ThrowsBadRequest()
        {
            w.Sessions.Setup(s => s.Get("u2")).Returns("p-gone");
            await Assert.ThrowsAsync<BadRequest>(() => Sut.Handle(new CreditCurrencyCommand(10, "u2", 100)));
        }

        [Fact]
        public async Task UTCID07_A_PlayerWithoutWallet_ThrowsInternalException()
        {
            var bare = new EntityInstance("p2", "player-def");
            w.Sessions.Setup(s => s.Get("u2")).Returns("p2");
            w.Query.Setup(q => q.GetEntity("p2")).Returns(bare);
            await Assert.ThrowsAsync<InternalException>(() => Sut.Handle(new CreditCurrencyCommand(10, "u2", 100)));
        }
    }

    // QuestService with no gacha: these tests never reach reward claiming
    public abstract class QuestTestBase
    {
        protected readonly Mock<IEventBus> events = new();
        protected readonly QuestService quests;
        protected readonly EntityInstance player = new("p1", "player-def");
        protected readonly QuestProgressInstance progress = new(new List<QuestProgressEntry>());

        protected QuestTestBase()
        {
            quests = new QuestService(null!, events.Object);
            player.AddComponent(progress);
        }

        protected string Store(QuestType type, int expiresInMinutes = 60, int requiredDefeats = 3, string target = "shroom-red")
        {
            var quest = new QuestInstanceDTO { Type = type, CreatedAt = DateTime.UtcNow, ExpiredAt = DateTime.UtcNow.AddMinutes(expiresInMinutes) };
            if (type == QuestType.Identification) quest.IdentificationConfig = new IdentificationQuestConfig { RequiredDefeatCount = requiredDefeats, TargetMushroomDefinitionId = target };
            if (type == QuestType.Categorizing) quest.CategorizingConfig = new CategorizingQuestConfig();
            if (type == QuestType.Shooting) quest.ShootingConfig = new ShootingQuestConfig();
            quests.StoreQuest(quest);
            return quest.Id!;
        }
    }

    public class UC46_AcceptQuest : QuestTestBase
    {
        [Fact]
        public void UTCID01_N_ShootingQuest_IsAccepted()
        {
            var id = Store(QuestType.Shooting);
            Assert.NotNull(quests.TryAcceptQuest(player, id));
            Assert.Equal(QuestProgressStatus.InProgress, progress.Entries.Single().Status);
        }

        [Fact]
        public void UTCID02_N_IdentificationQuest_StartsProgressAtZero()
        {
            var id = Store(QuestType.Identification, requiredDefeats: 5);
            quests.TryAcceptQuest(player, id);
            Assert.Equal(0, progress.Entries.Single().IdentificationProgress!.CorrectDefeatCount);
            Assert.Equal(5, progress.Entries.Single().IdentificationProgress!.RequiredDefeatCount);
        }

        [Fact]
        public void UTCID03_A_UnknownQuest_ReturnsNull()
        {
            Assert.Null(quests.TryAcceptQuest(player, "missing"));
        }

        [Fact]
        public void UTCID04_A_ExpiredQuest_ReturnsNull()
        {
            Assert.Null(quests.TryAcceptQuest(player, Store(QuestType.Shooting, expiresInMinutes: -1)));
        }

        [Fact]
        public void UTCID05_A_SameQuestTwice_ReturnsNull()
        {
            var id = Store(QuestType.Categorizing);
            quests.TryAcceptQuest(player, id);
            Assert.Null(quests.TryAcceptQuest(player, id));
            Assert.Single(progress.Entries);
        }

        [Fact]
        public void UTCID06_B_FourthActiveQuest_ReturnsNull()
        {
            for (var i = 0; i < Constraint.MAX_ACTIVE_QUESTS; i++)
                Assert.NotNull(quests.TryAcceptQuest(player, Store(QuestType.Shooting)));
            Assert.Null(quests.TryAcceptQuest(player, Store(QuestType.Shooting)));
        }

        [Fact]
        public void UTCID07_B_RequiredDefeatCountZero_ReturnsNull()
        {
            Assert.Null(quests.TryAcceptQuest(player, Store(QuestType.Identification, requiredDefeats: 0)));
        }

        [Fact]
        public void UTCID08_A_PlayerWithoutQuestProgress_ReturnsNull()
        {
            Assert.Null(quests.TryAcceptQuest(new EntityInstance("p2", "player-def"), Store(QuestType.Shooting)));
        }
    }

    public class UC46_SubmitQuestResult : QuestTestBase
    {
        [Fact]
        public void UTCID01_N_CompletedShooting_MarksCompleted()
        {
            var id = Store(QuestType.Shooting);
            quests.TryAcceptQuest(player, id);
            Assert.True(quests.TrySubmitQuestResult(player, id, true));
            Assert.Equal(QuestProgressStatus.Completed, progress.Entries.Single().Status);
        }

        [Fact]
        public void UTCID02_N_FailedCategorizing_MarksFailed()
        {
            var id = Store(QuestType.Categorizing);
            quests.TryAcceptQuest(player, id);
            Assert.True(quests.TrySubmitQuestResult(player, id, false));
            Assert.Equal(QuestProgressStatus.Failed, progress.Entries.Single().Status);
        }

        [Fact]
        public void UTCID03_A_QuestNotAccepted_ReturnsFalse()
        {
            Assert.False(quests.TrySubmitQuestResult(player, Store(QuestType.Shooting), true));
        }

        [Fact]
        public void UTCID04_A_IdentificationQuestSubmittedByClient_ReturnsFalse()
        {
            var id = Store(QuestType.Identification);
            quests.TryAcceptQuest(player, id);
            Assert.False(quests.TrySubmitQuestResult(player, id, true));
            Assert.Equal(QuestProgressStatus.InProgress, progress.Entries.Single().Status);
        }

        [Fact]
        public void UTCID05_A_SubmitTwice_SecondReturnsFalse()
        {
            var id = Store(QuestType.Shooting);
            quests.TryAcceptQuest(player, id);
            quests.TrySubmitQuestResult(player, id, true);
            Assert.False(quests.TrySubmitQuestResult(player, id, false));
            Assert.Equal(QuestProgressStatus.Completed, progress.Entries.Single().Status);
        }
    }

    public class UC46_IdentificationProgress : QuestTestBase
    {
        [Fact]
        public void UTCID01_N_DefeatTarget_IncreasesProgress()
        {
            var id = Store(QuestType.Identification, requiredDefeats: 3);
            quests.TryAcceptQuest(player, id);
            quests.HandleEntityDefeated(player, new EntityInstance("m1", "shroom-red"));
            Assert.Equal(1, progress.Entries.Single().IdentificationProgress!.CorrectDefeatCount);
        }

        [Fact]
        public void UTCID02_B_LastRequiredDefeat_CompletesQuest()
        {
            var id = Store(QuestType.Identification, requiredDefeats: 2);
            quests.TryAcceptQuest(player, id);
            quests.HandleEntityDefeated(player, new EntityInstance("m1", "shroom-red"));
            quests.HandleEntityDefeated(player, new EntityInstance("m2", "shroom-red"));
            Assert.Equal(QuestProgressStatus.Completed, progress.Entries.Single().Status);
        }

        [Fact]
        public void UTCID03_A_DefeatWrongMushroom_NoProgress()
        {
            var id = Store(QuestType.Identification, requiredDefeats: 3);
            quests.TryAcceptQuest(player, id);
            quests.HandleEntityDefeated(player, new EntityInstance("m1", "shroom-blue"));
            Assert.Equal(0, progress.Entries.Single().IdentificationProgress!.CorrectDefeatCount);
        }

        [Fact]
        public void UTCID04_B_ExtraDefeatAfterCompletion_ProgressCapped()
        {
            var id = Store(QuestType.Identification, requiredDefeats: 1);
            quests.TryAcceptQuest(player, id);
            quests.HandleEntityDefeated(player, new EntityInstance("m1", "shroom-red"));
            quests.HandleEntityDefeated(player, new EntityInstance("m2", "shroom-red"));
            Assert.Equal(1, progress.Entries.Single().IdentificationProgress!.CorrectDefeatCount);
            Assert.Equal(100f, progress.Entries.Single().IdentificationProgress!.Percentage);
        }
    }

    public class UC49_QueryQuests : QuestTestBase
    {
        [Fact]
        public void UTCID01_N_FilterByType_ReturnsOnlyThatType()
        {
            Store(QuestType.Shooting); Store(QuestType.Shooting); Store(QuestType.Categorizing);
            var (items, total) = quests.QueryQuests(new QuestInstanceQueryDTO { Type = QuestType.Shooting });
            Assert.Equal(2, total);
            Assert.All(items, q => Assert.Equal(QuestType.Shooting, q.Type));
        }

        [Fact]
        public void UTCID02_N_SecondPage_ReturnsRemainder()
        {
            for (var i = 0; i < 12; i++) Store(QuestType.Shooting);
            var (items, total) = quests.QueryQuests(new QuestInstanceQueryDTO { PageNumber = 2, PageSize = 10 });
            Assert.Equal(12, total);
            Assert.Equal(2, items.Count);
        }

        [Fact]
        public void UTCID03_B_PageSizeOver100_IsClampedTo100()
        {
            for (var i = 0; i < 105; i++) Store(QuestType.Shooting);
            Assert.Equal(100, quests.QueryQuests(new QuestInstanceQueryDTO { PageSize = 500 }).Items.Count);
        }

        [Fact]
        public void UTCID04_B_PageNumberZero_TreatedAsFirstPage()
        {
            Store(QuestType.Shooting);
            Assert.Single(quests.QueryQuests(new QuestInstanceQueryDTO { PageNumber = 0 }).Items);
        }

        [Fact]
        public void UTCID05_N_SearchByIdPrefix_FindsQuest()
        {
            var id = Store(QuestType.Shooting); Store(QuestType.Shooting);
            var (items, _) = quests.QueryQuests(new QuestInstanceQueryDTO { SearchTerm = id[..8].ToUpperInvariant() });
            Assert.Equal(id, items.Single().Id);
        }
    }

    public class UC47_QuestStatusTransition
    {
        private static QuestProgressEntry Entry(QuestProgressStatus s) => new("q", DateTime.UtcNow, s, null);

        [Theory]
        [InlineData(QuestProgressStatus.InProgress, QuestProgressStatus.Completed, true)]
        [InlineData(QuestProgressStatus.InProgress, QuestProgressStatus.Failed, true)]
        [InlineData(QuestProgressStatus.Completed, QuestProgressStatus.Rewarded, true)]
        [InlineData(QuestProgressStatus.InProgress, QuestProgressStatus.Rewarded, false)]
        [InlineData(QuestProgressStatus.Failed, QuestProgressStatus.Completed, false)]
        [InlineData(QuestProgressStatus.Rewarded, QuestProgressStatus.Completed, false)]
        public void UTCID01_N_StateDiagram_AllowsOnlyValidTransitions(QuestProgressStatus from, QuestProgressStatus to, bool allowed)
        {
            var entry = Entry(from);
            Assert.Equal(allowed, entry.TryUpdateStatus(to));
            Assert.Equal(allowed ? to : from, entry.Status);
        }
    }

    public class UC34_SpendMoney
    {
        [Fact]
        public void UTCID01_N_EnoughMoney_Deducts()
        {
            var wallet = new EconomicInstance(100);
            Assert.True(wallet.TrySpendMoney(30));
            Assert.Equal(70, wallet.CurrentMoney);
        }

        [Fact]
        public void UTCID02_B_SpendExactBalance_LeavesZero()
        {
            var wallet = new EconomicInstance(100);
            Assert.True(wallet.TrySpendMoney(100));
            Assert.Equal(0, wallet.CurrentMoney);
        }

        [Fact]
        public void UTCID03_A_NotEnoughMoney_KeepsBalance()
        {
            var wallet = new EconomicInstance(100);
            Assert.False(wallet.TrySpendMoney(101));
            Assert.Equal(100, wallet.CurrentMoney);
        }

        [Fact]
        public void UTCID04_A_NegativeSpend_IsRejected()
        {
            var wallet = new EconomicInstance(100);
            Assert.False(wallet.TrySpendMoney(-50));
            Assert.Equal(100, wallet.CurrentMoney);
        }
    }
}
