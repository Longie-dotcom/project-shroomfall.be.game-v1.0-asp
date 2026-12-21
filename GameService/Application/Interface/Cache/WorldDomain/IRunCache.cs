using Contract.DTO.Definition.WorldDomain;

namespace Application.Interface.Cache.WorldDomain
{
    public interface IRunCache
    {
        void Load(
            IEnumerable<RunDefinitionDTO> runData,
            IEnumerable<RunLevelDTO> levelData);
        IReadOnlyCollection<RunDefinitionDTO> GetAll();
        RunDefinitionDTO? Get(
            string runId);
        IReadOnlyList<RunLevelDTO> GetAllLevels();
        IReadOnlyList<string> GetRooms(
            string runId,
            int levelNumber);
        int GetFinalLevel(
            string runId);
        int GetNextLevel(
            string runId,
            int level);
    }
}
