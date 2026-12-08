using Application.Interface.Cache.EntityDomain.Component;
using Contract.DTO.Definition.EntityDomain.Component;
using Contract.Enum.MetaDomain.Effect;
using Domain.DomainException;
using ResponseCode;

namespace Infrastructure.Cache.EntityDomain.Component
{
    public class CharacteristicCache : ICharacteristicCache
    {
        #region Attributes
        private Dictionary<Guid, CharacteristicDefinitionDTO> byId = new();
        private Dictionary<string, CharacteristicDefinitionDTO> byEntityId = new();
        private Dictionary<(Guid CharacteristicId, AttributeType Type, int Level), (AttributeValueDTO Attribute, AttributeGrowthValueDTO Growth)> attributeLookup = new();
        private Dictionary<Guid, string> retiredEntityIds = new();
        #endregion

        #region Properties
        #endregion

        public CharacteristicCache() { }

        #region Methods
        public void Load(
            List<CharacteristicDefinitionDTO> data)
        {
            var newById = data.ToDictionary(x => x.ID!.Value, x => x);
            var newByEntityId = new Dictionary<string, CharacteristicDefinitionDTO>();
            var newAttributeLookup = new Dictionary<(Guid CharacteristicId, AttributeType Type, int Level), (AttributeValueDTO Attribute, AttributeGrowthValueDTO Growth)>();

            foreach (var item in data)
            {
                var key = item.EntityDefinitionID;

                if (newByEntityId.TryGetValue(key, out var existing))
                    throw new InternalException(
                        InfrastructureCode.CharacteristicCacheCode.DuplicateCharacteristicComponent,
                        $"Duplicate component detected for EntityDefinitionID '{key}' in {typeof(CharacteristicCache).Name}. Existing: {existing.ID}, New: {item.ID}");

                newByEntityId[key] = item;

                foreach (var attr in item.AttributeValues)
                {
                    foreach (var growth in attr.AttributeGrowthValues)
                    {
                        newAttributeLookup[(item.ID!.Value, attr.Type, growth.Level)] = (attr, growth);
                    }
                }
            }

            // Old IDs that this load drops, mapped to their entity so live entities still resolve
            var newRetired = new Dictionary<Guid, string>(retiredEntityIds);
            foreach (var (id, old) in byId)
            {
                if (!newById.ContainsKey(id))
                    newRetired[id] = old.EntityDefinitionID;
            }
            foreach (var id in newById.Keys)
                newRetired.Remove(id);

            // Swap only after a full build: readers never see a half-built cache, and a failed load keeps the old one
            byId = newById;
            byEntityId = newByEntityId;
            attributeLookup = newAttributeLookup;
            retiredEntityIds = newRetired;
        }

        public IEnumerable<CharacteristicDefinitionDTO> GetAll()
        {
            return byId.Values;
        }

        public CharacteristicDefinitionDTO? Get(
            Guid id)
        {
            return byId.TryGetValue(id, out var value) ? value : GetRetired(id);
        }

        public CharacteristicDefinitionDTO? GetByEntity(
            string entityDefinitionId)
        {
            byEntityId.TryGetValue(entityDefinitionId, out var value);
            return value;
        }

        public (AttributeValueDTO Attribute, AttributeGrowthValueDTO Growth)? GetAttributeValue(
            Guid characteristicId,
            int level,
            AttributeType type)
        {
            if (attributeLookup.TryGetValue((characteristicId, type, level), out var value))
                return value;

            // An ID replaced by a newer definition: read the entity's current characteristic instead
            var current = GetRetired(characteristicId);
            return current != null && attributeLookup.TryGetValue((current.ID!.Value, type, level), out value)
                ? value
                : null;
        }

        private CharacteristicDefinitionDTO? GetRetired(
            Guid id)
        {
            return retiredEntityIds.TryGetValue(id, out var entityId) ? GetByEntity(entityId) : null;
        }
        #endregion
    }
}