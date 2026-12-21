using Application.Interface.Cache.WorldDomain;
using Contract.DTO.Definition.WorldDomain;

namespace Infrastructure.Cache.WorldDomain
{
    public class RunCache : IRunCache
    {
        #region Attributes
        private Dictionary<string, RunDefinitionDTO> runs = new();
        private List<RunLevelDTO> levels = new();
        private Dictionary<(string RunId, int Level), List<string>> roomsByLevel = new();
        private Dictionary<string, int> finalLevels = new();
        private Dictionary<string, List<int>> levelNumbers = new();
        #endregion

        #region Properties
        #endregion

        public RunCache() { }

        #region Methods
        public void Load(
            IEnumerable<RunDefinitionDTO> runData,
            IEnumerable<RunLevelDTO> levelData)
        {
            // Build first, then swap: readers never see a half-built index
            var newRuns = runData.ToDictionary(x => x.Id);
            var newLevels = levelData.ToList();
            var newRoomsByLevel = newLevels
                .GroupBy(x => (x.RunDefinitionID, x.LevelNumber))
                .ToDictionary(g => g.Key, g => g.Select(x => x.RoomDefinitionID).ToList());
            var newFinalLevels = newLevels
                .GroupBy(x => x.RunDefinitionID)
                .ToDictionary(g => g.Key, g => g.Max(x => x.LevelNumber));
            var newLevelNumbers = newLevels
                .GroupBy(x => x.RunDefinitionID)
                .ToDictionary(g => g.Key, g => g.Select(x => x.LevelNumber).Distinct().OrderBy(x => x).ToList());

            runs = newRuns;
            levels = newLevels;
            roomsByLevel = newRoomsByLevel;
            finalLevels = newFinalLevels;
            levelNumbers = newLevelNumbers;
        }

        public IReadOnlyCollection<RunDefinitionDTO> GetAll()
        {
            return runs.Values.ToList();
        }

        public RunDefinitionDTO? Get(
            string runId)
        {
            return runs.TryGetValue(runId, out var run) ? run : null;
        }

        public IReadOnlyList<RunLevelDTO> GetAllLevels()
        {
            return levels;
        }

        public IReadOnlyList<string> GetRooms(
            string runId,
            int levelNumber)
        {
            return roomsByLevel.TryGetValue((runId, levelNumber), out var rooms) ? rooms : Array.Empty<string>();
        }

        public int GetFinalLevel(
            string runId)
        {
            return finalLevels.TryGetValue(runId, out var level) ? level : 0;
        }

        // Levels may skip numbers; 0 when none is above the given level
        public int GetNextLevel(
            string runId,
            int level)
        {
            return levelNumbers.TryGetValue(runId, out var numbers) ? numbers.FirstOrDefault(x => x > level) : 0;
        }
        #endregion
    }
}
