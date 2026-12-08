using Application.Interface.Cache.WorldDomain;
using Contract;
using Contract.DTO.Definition.WorldDomain;
using Domain.Shared;

namespace Infrastructure.Cache.WorldDomain
{
    public class RoomCache : IRoomCache
    {
        #region Attributes
        private Dictionary<string, RoomDefinitionDTO> map = new();
        private Dictionary<string, Dictionary<int, Dictionary<(int cx, int cy), CellDTO[,]>>> cellIndex = new();
        private Dictionary<string, List<EntitySpawnRuleDTO>> spawnRuleIndex = new();
        private Dictionary<string, List<int>> sortedLayers = new();
        #endregion

        #region Properties
        #endregion

        public RoomCache() { }

        #region Methods
        public void Load(
            IEnumerable<RoomDefinitionDTO> roomData,
            IEnumerable<CellDTO> cellData,
            IEnumerable<EntitySpawnRuleDTO> entitySpawnRuleData)
        {
            // Build everything into new dictionaries first; the world loop keeps reading the old ones meanwhile
            // ROOM DEFINITIONS
            var newMap = roomData.ToDictionary(
                room => room.Id);

            // CELL INDEX
            var newCellIndex = new Dictionary<string, Dictionary<int, Dictionary<(int cx, int cy), CellDTO[,]>>>();
            var newSortedLayers = new Dictionary<string, List<int>>();
            foreach (var roomGroup in cellData.GroupBy(
                cell => cell.RoomDefinitionID))
            {
                IndexCells(
                    roomGroup.Key,
                    roomGroup,
                    newCellIndex,
                    newSortedLayers);
            }

            // SPAWN RULE INDEX
            var newSpawnRuleIndex = new Dictionary<string, List<EntitySpawnRuleDTO>>();
            foreach (var roomGroup in entitySpawnRuleData.GroupBy(
                rule => rule.RoomDefinitionID))
            {
                newSpawnRuleIndex[roomGroup.Key] =
                    roomGroup.ToList();
            }

            // SWAP
            map = newMap;
            cellIndex = newCellIndex;
            sortedLayers = newSortedLayers;
            spawnRuleIndex = newSpawnRuleIndex;
        }

        public void Apply(
            IReadOnlyCollection<string> roomIds,
            IEnumerable<RoomDefinitionDTO> roomData,
            IEnumerable<CellDTO> cellData,
            IEnumerable<EntitySpawnRuleDTO> entitySpawnRuleData)
        {
            // Copy, drop the listed rooms, index their new data, then swap (same rule as Load: readers never see a half-built index)
            var newMap = new Dictionary<string, RoomDefinitionDTO>(map);
            var newCellIndex = new Dictionary<string, Dictionary<int, Dictionary<(int cx, int cy), CellDTO[,]>>>(cellIndex);
            var newSortedLayers = new Dictionary<string, List<int>>(sortedLayers);
            var newSpawnRuleIndex = new Dictionary<string, List<EntitySpawnRuleDTO>>(spawnRuleIndex);

            foreach (var roomId in roomIds)
            {
                newMap.Remove(roomId);
                newCellIndex.Remove(roomId);
                newSortedLayers.Remove(roomId);
                newSpawnRuleIndex.Remove(roomId);
            }

            foreach (var room in roomData)
                newMap[room.Id] = room;

            foreach (var roomGroup in cellData.GroupBy(cell => cell.RoomDefinitionID))
                IndexCells(roomGroup.Key, roomGroup, newCellIndex, newSortedLayers);

            foreach (var roomGroup in entitySpawnRuleData.GroupBy(rule => rule.RoomDefinitionID))
                newSpawnRuleIndex[roomGroup.Key] = roomGroup.ToList();

            map = newMap;
            cellIndex = newCellIndex;
            sortedLayers = newSortedLayers;
            spawnRuleIndex = newSpawnRuleIndex;
        }

        public IReadOnlyCollection<RoomDefinitionDTO> GetAll()
        {
            return map.Values.ToList();
        }

        public RoomDefinitionDTO? Get(
            string id)
        {
            return map.TryGetValue(id, out var room)
                ? room
                : null;
        }

        public CellDTO? GetTopCell(
            string roomId,
            int worldX,
            int worldY)
        {
            if (!cellIndex.TryGetValue(roomId, out var layers))
                return null;

            if (!sortedLayers.TryGetValue(roomId, out var sorted))
                return null;

            var (cx, cy, x, y) = ChunkMath.ToChunk(worldX, worldY, Constraint.CHUNK_SIZE);

            foreach (var z in sorted)
            {
                if (!layers.TryGetValue(z, out var chunks))
                    continue;

                if (!chunks.TryGetValue((cx, cy), out var grid))
                    continue;

                var cell = grid[x, y];

                if (cell != null)
                    return cell;
            }

            return null;
        }

        public IReadOnlyList<EntitySpawnRuleDTO> GetSpawnRules(
            string roomId)
        {
            return spawnRuleIndex.TryGetValue(
                roomId,
                out var rules)
                ? rules
                : Array.Empty<EntitySpawnRuleDTO>();
        }

        private void IndexCells(
            string roomId,
            IEnumerable<CellDTO> cells,
            Dictionary<string, Dictionary<int, Dictionary<(int cx, int cy), CellDTO[,]>>> cellIndex,
            Dictionary<string, List<int>> sortedLayers)
        {
            var layerMap = new Dictionary<int, Dictionary<(int cx, int cy), CellDTO[,]>>();

            foreach (var layerGroup in cells.GroupBy(c => c.Z))
            {
                int z = layerGroup.Key;

                var chunks = new Dictionary<(int cx, int cy), CellDTO[,]>();

                foreach (var chunkGroup in layerGroup.GroupBy(c =>
                {
                    var (cx, cy) = ChunkMath.ToChunkOnly(c.X, c.Y, Constraint.CHUNK_SIZE);

                    return (cx, cy);
                }))
                {
                    var (cx, cy) = chunkGroup.Key;

                    var grid = new CellDTO[Constraint.CHUNK_SIZE, Constraint.CHUNK_SIZE];

                    foreach (var cell in chunkGroup)
                    {
                        int lx = cell.X - cx * Constraint.CHUNK_SIZE;
                        int ly = cell.Y - cy * Constraint.CHUNK_SIZE;
                        grid[lx, ly] = cell;
                    }

                    chunks[(cx, cy)] = grid;
                }

                layerMap[z] = chunks;
            }

            cellIndex[roomId] = layerMap;

            // IMPORTANT: sort layers once
            sortedLayers[roomId] = layerMap.Keys
                .OrderByDescending(z => z)
                .ToList();
        }
        #endregion
    }
}