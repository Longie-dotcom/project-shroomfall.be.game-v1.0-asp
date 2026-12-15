using Application.Service.EntityService;
using Contract.DTO.Definition.EntityDomain.Component;
using Contract.Enum.MetaDomain.Effect;
using Domain.Runtime.EntityDomain.Component;
using Infrastructure.Cache.EntityDomain.Component;
using Xunit;

namespace GameUnitTests
{
    public class ProgressionTests
    {
        private static CharacteristicInstance At(float experience) => new(Guid.NewGuid(), experience);

        [Fact]
        public void Curve_Is100TimesLevelToThe1Point5()
        {
            Assert.Equal(100f, CharacteristicService.ExperienceToNextLevel(1), 3);
            Assert.Equal(800f, CharacteristicService.ExperienceToNextLevel(4), 3);
        }

        [Fact]
        public void AddExperience_PartialLevel_MovesTheFractionOnly()
        {
            var c = At(1f);

            int gained = c.AddExperience(25f, CharacteristicService.ExperienceToNextLevel);

            Assert.Equal(0, gained);
            Assert.Equal(1, c.CurrentLevel);
            Assert.Equal(1.25f, c.Experience, 4);
        }

        [Fact]
        public void AddExperience_CarriesOverSeveralLevels()
        {
            // 1 -> 2 costs 100, 2 -> 3 costs ~282.84; 400 points = two levels and ~17.16 into level 3 (cost ~519.62)
            var c = At(1f);

            int gained = c.AddExperience(400f, CharacteristicService.ExperienceToNextLevel);

            Assert.Equal(2, gained);
            Assert.Equal(3, c.CurrentLevel);
            Assert.Equal(3f + (400f - 100f - 282.8427f) / 519.6152f, c.Experience, 3);
        }

        [Fact]
        public void AddExperience_ExactBoundary_LevelsUp()
        {
            var c = At(1.5f);

            int gained = c.AddExperience(50f, CharacteristicService.ExperienceToNextLevel);

            Assert.Equal(1, gained);
            Assert.Equal(2f, c.Experience);
        }

        [Fact]
        public void AddExperience_TinyRemainder_NeverRoundsIntoTheNextLevel()
        {
            var c = At(1f);

            c.AddExperience(99.99999f, CharacteristicService.ExperienceToNextLevel);

            Assert.Equal(1, c.CurrentLevel);
        }

        [Fact]
        public void StatLookup_PastTheHighestDesignedLevel_UsesThatLevel()
        {
            var id = Guid.NewGuid();
            var cache = new CharacteristicCache();
            cache.Load(new()
            {
                new CharacteristicDefinitionDTO
                {
                    ID = id,
                    EntityDefinitionID = "player",
                    AttributeValues = new()
                    {
                        new AttributeValueDTO
                        {
                            Type = AttributeType.Health,
                            AttributeGrowthValues = new()
                            {
                                new AttributeGrowthValueDTO { Level = 1, GrowthValue = 0 },
                                new AttributeGrowthValueDTO { Level = 2, GrowthValue = 10 }
                            }
                        }
                    }
                }
            });

            Assert.Equal(10, cache.GetAttributeValue(id, 2, AttributeType.Health)!.Value.Growth.GrowthValue);
            Assert.Equal(10, cache.GetAttributeValue(id, 50, AttributeType.Health)!.Value.Growth.GrowthValue);
        }
    }
}
