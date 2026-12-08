using Contract.DTO.Definition.WorldDomain;

namespace Application.Interface.Cache.WorldDomain
{
    public interface IRoomCache
    {
        void Load(
            IEnumerable<RoomDefinitionDTO> roomData,
            IEnumerable<CellDTO> cellData,
            IEnumerable<EntitySpawnRuleDTO> entitySpawnRuleData);

        // Replaces only the listed rooms (a listed room missing from roomData is removed)
        void Apply(
            IReadOnlyCollection<string> roomIds,
            IEnumerable<RoomDefinitionDTO> roomData,
            IEnumerable<CellDTO> cellData,
            IEnumerable<EntitySpawnRuleDTO> entitySpawnRuleData);
        IReadOnlyCollection<RoomDefinitionDTO> GetAll();
        RoomDefinitionDTO? Get(
            string id);
        CellDTO? GetTopCell(
            string roomId,
            int worldX,
            int worldY);
        IReadOnlyList<EntitySpawnRuleDTO> GetSpawnRules(
            string roomId);
    }
}
