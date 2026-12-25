using Application.Interface.Repository.Base;
using Contract.Enum.EntityDomain;
using Domain.Snapshot.EntityDomain;

namespace Application.Interface.Repository
{
    public interface IEntitySnapshotRepository : IGenericRepository<EntitySnapshot>, IRepository
    {
        Task<IEnumerable<EntitySnapshot>> GetByRoomIdAsync(
            string roomSpatialId);
        Task<IEnumerable<EntitySnapshot>> GetPlayerSnapshotByUserIdAsync(
            string userId);
        Task<IEnumerable<EntitySnapshot>> GetTopPlayersAsync(
            string? playerDefinitionId,
            TopPlayerType type,
            int count);
        Task DeleteMissingUnownedEntitiesInRoomAsync(
            string roomSpatialId,
            IEnumerable<string> activeEntityIds);
    }
}
