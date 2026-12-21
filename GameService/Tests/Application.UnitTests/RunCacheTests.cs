using Contract.DTO.Definition.WorldDomain;
using Infrastructure.Cache.WorldDomain;
using Xunit;

namespace GameUnitTests
{
    public class RunCacheTests
    {
        [Fact]
        public void NextLevel_SkipsMissingNumbers_AndIsZeroAfterTheLast()
        {
            var cache = new RunCache();
            cache.Load(
                new[] { new RunDefinitionDTO { Id = "woods" } },
                new[] { 19, 20, 20, 25 }.Select(n => new RunLevelDTO { RunDefinitionID = "woods", LevelNumber = n, RoomDefinitionID = "forest" }));

            Assert.Equal(20, cache.GetNextLevel("woods", 19));
            Assert.Equal(25, cache.GetNextLevel("woods", 20));
            Assert.Equal(0, cache.GetNextLevel("woods", 25));
            Assert.Equal(25, cache.GetFinalLevel("woods"));
            Assert.Equal(0, cache.GetNextLevel("missing", 1));
        }
    }
}
