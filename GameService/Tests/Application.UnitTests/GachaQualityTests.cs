using Application.Service.MetaService;
using Contract.DTO.Definition.MetaDomain;
using Contract.Enum.MetaDomain.Item;
using Xunit;

namespace GameUnitTests
{
    public class GachaQualityTests
    {
        private static HashSet<ItemQuality> Roll(UpgradeConfigDTO? upgrade) =>
            Enumerable.Range(0, 500).Select(_ => GachaService.RollQuality(new ItemDefinitionDTO { UpgradeConfig = upgrade })).ToHashSet();

        [Fact]
        public void ItemWithoutUpgrade_IsAlwaysLow()
        {
            Assert.Equal(new[] { ItemQuality.Low }, Roll(null));
            Assert.Equal(new[] { ItemQuality.Low }, Roll(new UpgradeConfigDTO()));
        }

        [Fact]
        public void UpgradableItem_CanRollEveryQuality()
        {
            var upgrade = new UpgradeConfigDTO { Steps = new() { new UpgradeStepDTO() } };

            Assert.Equal(Enum.GetValues<ItemQuality>().Length, Roll(upgrade).Count);
        }
    }
}
