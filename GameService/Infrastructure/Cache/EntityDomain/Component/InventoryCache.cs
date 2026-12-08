using Application.Interface.Cache.EntityDomain.Component;
using Contract.DTO.Definition.EntityDomain.Component;
using Domain.DomainException;
using ResponseCode;

namespace Infrastructure.Cache.EntityDomain.Component
{
    public class InventoryCache : IInventoryCache
    {
        #region Attributes
        private Dictionary<Guid, InventoryDefinitionDTO> byId = new();
        private Dictionary<string, InventoryDefinitionDTO> byEntityId = new();
        private Dictionary<Guid, string> retiredEntityIds = new();
        #endregion

        #region Properties
        #endregion

        public InventoryCache() { }

        #region Methods
        public void Load(
            List<InventoryDefinitionDTO> data)
        {
            var newById = data.ToDictionary(x => x.ID!.Value, x => x);
            var newByEntityId = new Dictionary<string, InventoryDefinitionDTO>();

            foreach (var item in data)
            {
                var key = item.EntityDefinitionID;

                if (newByEntityId.TryGetValue(key, out var existing))
                    throw new InternalException(
                        InfrastructureCode.InventoryCacheCode.DuplicateInventoryComponent,
                        $"Duplicate component detected for EntityDefinitionID '{key}' in {typeof(InventoryCache).Name}. Existing: {existing.ID}, New: {item.ID}");

                newByEntityId[key] = item;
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
            retiredEntityIds = newRetired;
        }

        public IEnumerable<InventoryDefinitionDTO> GetAll()
        {
            return byId.Values;
        }

        public InventoryDefinitionDTO? Get(
            Guid id)
        {
            // An ID replaced by a newer definition resolves to the entity's current inventory
            if (byId.TryGetValue(id, out var value))
                return value;
            return retiredEntityIds.TryGetValue(id, out var entityId) ? GetByEntity(entityId) : null;
        }

        public InventoryDefinitionDTO? GetByEntity(
            string entityDefinitionId)
        {
            byEntityId.TryGetValue(entityDefinitionId, out var value);
            return value;
        }
        #endregion
    }
}