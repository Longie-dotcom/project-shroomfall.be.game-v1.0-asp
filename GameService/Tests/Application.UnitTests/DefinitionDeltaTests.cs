using Application.Interface.Cache;
using Application.Interface.Utility;
using Contract.DTO.Definition.EntityDomain;
using Contract.DTO.Definition.EntityDomain.Component;
using Contract.DTO.Definition.LocalizationDomain;
using Contract.DTO.Definition.MetaDomain;
using Contract.DTO.Definition.WorldDomain;
using Contract.DTO.Messaging;
using Infrastructure.Cache;
using Infrastructure.Cache.EntityDomain;
using Infrastructure.Cache.EntityDomain.Component;
using Infrastructure.Cache.LocalizationDomain;
using Infrastructure.Cache.MetaDomain;
using Infrastructure.Cache.WorldDomain;
using Moq;
using Xunit;

namespace GameUnitTests
{
    // One class on purpose: CacheProvider keeps the loaded version in a static, so these must not run in parallel
    public class DefinitionDeltaTests
    {
        private readonly CacheProvider cache = new(
            new Mock<ITelemetryQueue>().Object,
            new AICache(), new AppearanceCache(), new CollisionCache(), new CharacteristicCache(),
            new InventoryCache(), new LifetimeCache(), new ProjectileCache(), new TriggeredEffectCache(),
            new EntityCache(), new LocaleCache(), new EffectCache(), new ItemCache(), new RoomCache(), new RunCache());

        private static AIDefinitionDTO AI(string entityId) => new() { ID = Guid.NewGuid(), EntityDefinitionID = entityId };

        private async Task LoadVersionOne()
        {
            await cache.LoadAllAsync(new DefinitionCacheDTO
            {
                Version = 1,
                Entities = new() { new EntityDefinitionDTO { Id = "slime" }, new EntityDefinitionDTO { Id = "bat" } },
                AIs = new() { AI("slime"), AI("bat") },
                Items = new() { new ItemDefinitionDTO { Id = "sword" } },
                Rooms = new() { new RoomDefinitionDTO { Id = "forest" }, new RoomDefinitionDTO { Id = "cave" } },
                Cells = new() { new CellDTO { RoomDefinitionID = "forest", X = 0, Y = 0, Z = 0 }, new CellDTO { RoomDefinitionID = "cave", X = 0, Y = 0, Z = 0 } },
                Locales = new() { new LocaleDTO { Code = "en", IsDefault = true } },
                Runs = new() { new RunDefinitionDTO { Id = "woods" } },
                RunLevels = new() { new RunLevelDTO { RunDefinitionID = "woods", LevelNumber = 1, RoomDefinitionID = "forest" } }
            });
        }

        [Fact]
        public async Task Delta_KeepsRunsUnlessFullRuns_ThenReplacesThem()
        {
            await LoadVersionOne();

            await cache.ApplyDeltaAsync(new DefinitionDeltaDTO { BaseVersion = 1, Version = 2, ItemIDs = new() { "sword" } });
            Assert.Equal(1, cache.Run.GetFinalLevel("woods"));

            await cache.ApplyDeltaAsync(new DefinitionDeltaDTO
            {
                BaseVersion = 2,
                Version = 3,
                FullRuns = true,
                Changes = new DefinitionCacheDTO
                {
                    Runs = new() { new RunDefinitionDTO { Id = "woods" } },
                    RunLevels = new()
                    {
                        new RunLevelDTO { RunDefinitionID = "woods", LevelNumber = 1, RoomDefinitionID = "forest" },
                        new RunLevelDTO { RunDefinitionID = "woods", LevelNumber = 2, RoomDefinitionID = "cave" },
                        new RunLevelDTO { RunDefinitionID = "woods", LevelNumber = 2, RoomDefinitionID = "forest" }
                    }
                }
            });

            Assert.Equal(2, cache.Run.GetFinalLevel("woods"));
            Assert.Equal(new[] { "cave", "forest" }, cache.Run.GetRooms("woods", 2).OrderBy(x => x));
            Assert.Empty(cache.Run.GetRooms("woods", 3));
        }

        [Fact]
        public async Task Delta_ReplacesOnlyListedDefinitions_AndRemovesMissingOnes()
        {
            await LoadVersionOne();
            var newSlimeAi = AI("slime");

            var result = await cache.ApplyDeltaAsync(new DefinitionDeltaDTO
            {
                BaseVersion = 1,
                Version = 2,
                EntityIDs = new() { "slime", "bat" }, // bat is listed but not sent: deleted
                RoomIDs = new() { "forest" },
                Changes = new DefinitionCacheDTO
                {
                    Entities = new() { new EntityDefinitionDTO { Id = "slime" } },
                    AIs = new() { newSlimeAi },
                    Rooms = new() { new RoomDefinitionDTO { Id = "forest" } },
                    Cells = new() { new CellDTO { RoomDefinitionID = "forest", X = 1, Y = 1, Z = 0 } }
                }
            });

            Assert.Equal(DeltaResult.Applied, result);
            Assert.Equal(2, cache.Version);
            Assert.Null(cache.Entity.Get("bat"));
            Assert.Null(cache.AI.GetByEntity("bat"));
            Assert.Equal(newSlimeAi.ID, cache.AI.GetByEntity("slime")!.ID);
            Assert.NotNull(cache.Item.Get("sword"));                    // untouched category stays
            Assert.Null(cache.Room.GetTopCell("forest", 0, 0));          // forest redrawn
            Assert.NotNull(cache.Room.GetTopCell("forest", 1, 1));
            Assert.NotNull(cache.Room.GetTopCell("cave", 0, 0));         // untouched room stays
            Assert.Single(cache.Locale.GetAll());
        }

        [Fact]
        public async Task Delta_OnTopOfAnotherVersion_ReportsGapAndChangesNothing()
        {
            await LoadVersionOne();

            var result = await cache.ApplyDeltaAsync(new DefinitionDeltaDTO
            {
                BaseVersion = 5,
                Version = 6,
                EntityIDs = new() { "slime" }
            });

            Assert.Equal(DeltaResult.VersionGap, result);
            Assert.Equal(1, cache.Version);
            Assert.NotNull(cache.Entity.Get("slime"));
        }

        [Fact]
        public async Task Delta_AlreadyLoaded_IsSkipped()
        {
            await LoadVersionOne();

            var result = await cache.ApplyDeltaAsync(new DefinitionDeltaDTO { BaseVersion = 0, Version = 1, FullEntities = true });

            Assert.Equal(DeltaResult.AlreadyApplied, result);
            Assert.NotNull(cache.Entity.Get("slime"));
        }

        [Fact]
        public async Task Delta_FullCategory_ReplacesTheWholeCategory()
        {
            await LoadVersionOne();

            await cache.ApplyDeltaAsync(new DefinitionDeltaDTO
            {
                BaseVersion = 1,
                Version = 2,
                FullItems = true,
                Changes = new DefinitionCacheDTO { Items = new() { new ItemDefinitionDTO { Id = "bow" } } }
            });

            Assert.Null(cache.Item.Get("sword"));
            Assert.NotNull(cache.Item.Get("bow"));
        }
    }
}
