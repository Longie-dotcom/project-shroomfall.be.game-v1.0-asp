using Contract.DTO.Definition.EntityDomain.Component;
using Contract.Enum.MetaDomain.Effect;
using Infrastructure.Cache.EntityDomain.Component;
using Xunit;

namespace GameUnitTests
{
    // The management service saves a component under a new ID; entities spawned before the update hold the old one
    public class ReplacedComponentIdTests
    {
        private static CharacteristicDefinitionDTO Slime(float maxHealth) => new()
        {
            ID = Guid.NewGuid(),
            EntityDefinitionID = "slime",
            AttributeValues = new()
            {
                new AttributeValueDTO
                {
                    Type = AttributeType.Health,
                    Max = maxHealth,
                    AttributeGrowthValues = new() { new AttributeGrowthValueDTO { Level = 1 } }
                }
            }
        };

        [Fact]
        public void Characteristic_OldId_ResolvesToCurrentDefinition()
        {
            var cache = new CharacteristicCache();
            var v1 = Slime(10);
            cache.Load(new() { v1 });

            var v2 = Slime(50);
            cache.Load(new() { v2 });
            cache.Load(new() { Slime(80) }); // a second update must still resolve the first ID

            Assert.Equal(80, cache.GetAttributeValue(v1.ID!.Value, 1, AttributeType.Health)!.Value.Attribute.Max);
            Assert.Equal(80, cache.GetAttributeValue(v2.ID!.Value, 1, AttributeType.Health)!.Value.Attribute.Max);
            Assert.Equal(80, cache.Get(v1.ID!.Value)!.AttributeValues[0].Max);
        }

        [Fact]
        public void Characteristic_DeletedEntity_OldIdResolvesToNothing()
        {
            var cache = new CharacteristicCache();
            var v1 = Slime(10);
            cache.Load(new() { v1 });
            cache.Load(new());

            Assert.Null(cache.GetAttributeValue(v1.ID!.Value, 1, AttributeType.Health));
        }

        [Fact]
        public void Inventory_OldId_ResolvesToCurrentDefinition()
        {
            var cache = new InventoryCache();
            var v1 = new InventoryDefinitionDTO { ID = Guid.NewGuid(), EntityDefinitionID = "slime", SlotCount = 2 };
            cache.Load(new() { v1 });
            cache.Load(new() { new InventoryDefinitionDTO { ID = Guid.NewGuid(), EntityDefinitionID = "slime", SlotCount = 5 } });

            Assert.Equal(5, cache.Get(v1.ID!.Value)!.SlotCount);
        }
    }
}
