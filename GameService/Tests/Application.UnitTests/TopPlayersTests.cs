using Application.Feature.Game.Command;
using Application.Feature.Game.Handler;
using Application.Interface.Cache;
using Application.Interface.Repository;
using Application.Interface.Repository.Base;
using Application.Mapper;
using AutoMapper;
using Contract;
using Contract.Common;
using Contract.DTO.Definition.EntityDomain.Component;
using Contract.DTO.Feature.Game.Command;
using Contract.DTO.Feature.Game.Response;
using Contract.Enum.EntityDomain;
using Domain.Abstraction;
using Domain.DomainException;
using Domain.Snapshot.EntityDomain;
using Domain.Snapshot.EntityDomain.Component;
using Infrastructure.Configuration;
using Infrastructure.Persistence;
using Infrastructure.Repository;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Moq;
using Xunit;

namespace GameUnitTests
{
    public class UC_FetchTopPlayers
    {
        private readonly Mock<IEntitySnapshotRepository> repo = new();
        private readonly Mock<ICacheProvider> cache = new();

        public UC_FetchTopPlayers()
        {
            cache.Setup(c => c.Entity.Get("witch")).Returns(new EntityDefinitionDTO { Id = "witch", Type = EntityType.Player });
            cache.Setup(c => c.Entity.Get("slime")).Returns(new EntityDefinitionDTO { Id = "slime", Type = EntityType.Creature });
        }

        private Task<List<TopPlayerDTO>> Fetch(string? classId, TopPlayerType type, int count)
        {
            var uow = new Mock<IUnitOfWork>();
            uow.Setup(u => u.GetRepository<IEntitySnapshotRepository>()).Returns(repo.Object);
            var mapper = new MapperConfiguration(c => c.AddProfile<DTOMapper>(), NullLoggerFactory.Instance).CreateMapper();
            return new FetchTopPlayersHandler(uow.Object, cache.Object, mapper).Handle(
                new FetchTopPlayersCommand(new TopPlayerQueryDTO { PlayerDefinitionID = classId, Type = type, Count = count }));
        }

        private static EntitySnapshot Witch(float experience) => new()
        {
            ID = "p1",
            DefinitionID = "witch",
            Components = new()
            {
                new OwnershipSnapshot { UserID = "u1", Name = "Mira" },
                new AppearanceSnapshot { SkinID = "witch", SkinColor = new HSV(0.1f, 0.5f, 0.9f), HairID = "hair-long" },
                new CharacteristicSnapshot { CurrentLevel = 7, Experience = experience },
                new EconomicSnapshot { CurrentMoney = 900 }
            }
        };

        [Theory]
        [InlineData(TopPlayerType.Experience, null)]
        [InlineData(TopPlayerType.Money, 900)]
        public async Task ReturnsTheEntry_WithMoneyOnlyForTheRichest(TopPlayerType type, int? money)
        {
            repo.Setup(r => r.GetTopPlayersAsync("witch", type, 3)).ReturnsAsync(new[] { Witch(7.25f) });

            var entry = Assert.Single(await Fetch("witch", type, 3));

            Assert.Equal("Mira", entry.PlayerName);
            Assert.Equal("witch", entry.PlayerDefinitionID);
            Assert.Equal("hair-long", entry.PlayerAppearance.HairID);
            Assert.Equal(0.9f, entry.PlayerAppearance.SkinColor.V);
            Assert.Equal(7, entry.CurrentLevel);
            Assert.Equal(7.25f, entry.Experience);
            Assert.Equal(money, entry.CurrentMoney);
        }

        [Fact]
        public async Task OldDocumentWithoutExperience_FallsBackToTheLevel()
        {
            repo.Setup(r => r.GetTopPlayersAsync(null, TopPlayerType.Experience, 1)).ReturnsAsync(new[] { Witch(0f) });

            Assert.Equal(7f, Assert.Single(await Fetch(null, TopPlayerType.Experience, 1)).Experience);
        }

        [Fact]
        public async Task PlayerWithoutAppearance_IsStillReturned()
        {
            var player = Witch(7.25f);
            player.Components.RemoveAll(c => c is AppearanceSnapshot);
            repo.Setup(r => r.GetTopPlayersAsync(null, TopPlayerType.Experience, 1)).ReturnsAsync(new[] { player });

            Assert.Equal("Mira", Assert.Single(await Fetch(null, TopPlayerType.Experience, 1)).PlayerName);
        }

        [Theory]
        [InlineData("witch", 0)]
        [InlineData("witch", Constraint.MAX_TOP_PLAYERS + 1)]
        [InlineData("slime", 1)]
        [InlineData("missing", 1)]
        public async Task InvalidInput_IsRejected(string classId, int count)
        {
            await Assert.ThrowsAsync<BadRequest>(() => Fetch(classId, TopPlayerType.Experience, count));
            repo.VerifyNoOtherCalls();
        }
    }

    // Renders the query the repository sends, so no database is needed
    public class TopPlayersQueryTests
    {
        // Same registration as the server: without it the type filter renders empty
        static TopPlayersQueryTests() => PersistenceConfiguration.RegisterMongoTypes();

        private static async Task<(BsonDocument filter, BsonDocument sort, int? limit)> Query(string? classId, TopPlayerType type, int count)
        {
            FilterDefinition<EntitySnapshot>? filter = null;
            FindOptions<EntitySnapshot, EntitySnapshot>? options = null;

            var collection = new Mock<IMongoCollection<EntitySnapshot>>();
            collection.Setup(c => c.FindAsync(It.IsAny<FilterDefinition<EntitySnapshot>>(), It.IsAny<FindOptions<EntitySnapshot, EntitySnapshot>>(), It.IsAny<CancellationToken>()))
                .Callback((FilterDefinition<EntitySnapshot> f, FindOptions<EntitySnapshot, EntitySnapshot> o, CancellationToken _) => (filter, options) = (f, o))
                .ReturnsAsync(Mock.Of<IAsyncCursor<EntitySnapshot>>());
            var database = new Mock<IMongoDatabase>();
            database.Setup(d => d.GetCollection<EntitySnapshot>(nameof(EntitySnapshot), null)).Returns(collection.Object);

            await new EntitySnapshotRepository(new GameDBContext(database.Object)).GetTopPlayersAsync(classId, type, count);

            var args = new RenderArgs<EntitySnapshot>(BsonSerializer.LookupSerializer<EntitySnapshot>(), BsonSerializer.SerializerRegistry);
            return (filter!.Render(args), options!.Sort.Render(args), options.Limit);
        }

        [Fact]
        public async Task ByExperience_FiltersTheClass_SortsAndLimits()
        {
            var (filter, sort, limit) = await Query("witch", TopPlayerType.Experience, 3);

            Assert.Equal("witch", filter["DefinitionID"].AsString);
            Assert.Contains(nameof(OwnershipSnapshot), filter["Components"].ToJson());
            Assert.Equal(BsonDocument.Parse("{ 'Components.CurrentLevel': -1, 'Components.Experience': -1, _id: 1 }"), sort);
            Assert.Equal(3, limit);
        }

        [Fact]
        public async Task ByMoney_AnyClass_HasNoClassFilter()
        {
            var (filter, sort, limit) = await Query(null, TopPlayerType.Money, 1);

            Assert.False(filter.Contains("DefinitionID"));
            Assert.Contains(nameof(OwnershipSnapshot), filter["Components"].ToJson());
            Assert.Equal(BsonDocument.Parse("{ 'Components.CurrentMoney': -1, _id: 1 }"), sort);
            Assert.Equal(1, limit);
        }

        // The sort paths are strings: a second component with the same field would mix into the ranking
        [Theory]
        [InlineData("CurrentLevel")]
        [InlineData("Experience")]
        [InlineData("CurrentMoney")]
        public void RankedField_BelongsToOneComponent(string field)
        {
            Assert.Single(typeof(ComponentSnapshot).Assembly.GetTypes(),
                t => t.IsSubclassOf(typeof(ComponentSnapshot)) && t.GetProperty(field) != null);
        }
    }
}
