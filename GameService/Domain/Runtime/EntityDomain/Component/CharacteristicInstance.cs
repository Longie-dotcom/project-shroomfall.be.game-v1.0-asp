using Contract;
using Contract.Enum.MetaDomain.Effect;
using Domain.Abstraction;
using Domain.DomainException;
using ResponseCode;

namespace Domain.Runtime.EntityDomain.Component
{
    public class CharacteristicInstance : ComponentInstance
    {
        #region Attributes
        private readonly Dictionary<AttributeType, float> cores;
        private readonly Dictionary<AttributeType, float> vitals;
        #endregion

        #region Properties
        public float Experience { get; private set; }
        public int CurrentLevel => (int)Experience;
        #endregion

        public CharacteristicInstance(
            Guid definitionId,
            float experience) : base(definitionId)
        {
            Experience = experience;
            vitals = new Dictionary<AttributeType, float>();
            cores = new Dictionary<AttributeType, float>();
        }

        #region Methods
        // Points needed to go from level to level + 1
        public static float ExperienceToNextLevel(
            int level)
        {
            return Constraint.EXPERIENCE_BASE * MathF.Pow(level, Constraint.EXPERIENCE_EXPONENT);
        }

        public int AddExperience(
            float points)
        {
            int startLevel = CurrentLevel;
            while (points > 0f)
            {
                int level = CurrentLevel;
                float need = ExperienceToNextLevel(level);
                float toNext = (level + 1 - Experience) * need;
                if (points < toNext)
                {
                    // Never round up into the next level: that would grant a level-up the points did not pay for
                    Experience = MathF.Min(Experience + points / need, MathF.BitDecrement(level + 1f));
                    break;
                }
                points -= toNext;
                Experience = level + 1;
            }
            return CurrentLevel - startLevel;
        }

        public IReadOnlyDictionary<AttributeType, float> GetVitals()
        {
            return vitals;
        }

        public float GetVital(
            AttributeType type)
        {
            return vitals.TryGetValue(type, out var v) ? v : 0f;
        }

        public void SetVital(
            AttributeType type,
            float value)
        {
            if (AttributeDefinitions.Get(type).DomainType != DomainType.Vital)
                throw new InternalException(
                    DomainCode.CharacteristicInstanceCode.NotAVitalAttribute,
                    $"Stat modification rejected for definition '{DefinitionID}'. The attribute type '{type}' is not configured as a Vital field.");

            vitals[type] = value;
        }

        public IReadOnlyDictionary<AttributeType, float> GetCores()
        {
            return cores;
        }

        public float GetCore(
            AttributeType type)
        {
            return cores.TryGetValue(type, out var v) ? v : 0f;
        }

        public void SetCore(
            AttributeType type,
            float value)
        {
            if (AttributeDefinitions.Get(type).DomainType != DomainType.Core)
                throw new InternalException(
                    DomainCode.CharacteristicInstanceCode.NotACoreAttribute,
                    $"Stat modification rejected for definition '{DefinitionID}'. The attribute type '{type}' is not configured as a Core field.");

            cores[type] = value;
        }
        #endregion
    }
}