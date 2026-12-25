using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Cache;
using Application.Interface.Repository;
using Application.Interface.Repository.Base;
using AutoMapper;
using Contract;
using Contract.DTO.Feature.Game.Response;
using Contract.DTO.Runtime.EntityDomain.Component;
using Contract.Enum.EntityDomain;
using Domain.DomainException;
using Domain.Snapshot.EntityDomain;
using Domain.Snapshot.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class FetchTopPlayersHandler : IHandler<FetchTopPlayersCommand, List<TopPlayerDTO>>
    {
        #region Attributes
        private readonly IUnitOfWork nonRelational;
        private readonly ICacheProvider cacheProvider;
        private readonly IMapper mapper;
        #endregion

        #region Properties
        #endregion

        public FetchTopPlayersHandler(
            IUnitOfWork nonRelational,
            ICacheProvider cacheProvider,
            IMapper mapper)
        {
            this.nonRelational = nonRelational;
            this.cacheProvider = cacheProvider;
            this.mapper = mapper;
        }

        #region Methods
        public async Task<List<TopPlayerDTO>> Handle(
            FetchTopPlayersCommand command)
        {
            var dto = command.DTO;

            if (dto.Count < 1 || dto.Count > Constraint.MAX_TOP_PLAYERS)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.FetchTopPlayersCountInvalid,
                    $"Count must be between 1 and {Constraint.MAX_TOP_PLAYERS}");

            if (!string.IsNullOrEmpty(dto.PlayerDefinitionID)
                && cacheProvider.Entity.Get(dto.PlayerDefinitionID)?.Type != EntityType.Player)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.FetchTopPlayersClassInvalid,
                    $"'{dto.PlayerDefinitionID}' is not a player class");

            var repo = nonRelational.GetRepository<IEntitySnapshotRepository>();
            var snapshots = await repo.GetTopPlayersAsync(dto.PlayerDefinitionID, dto.Type, dto.Count);

            return snapshots.Select(snapshot => ToDTO(snapshot, dto.Type)).ToList();
        }

        private TopPlayerDTO ToDTO(
            EntitySnapshot snapshot,
            TopPlayerType type)
        {
            var characteristic = snapshot.GetComponent<CharacteristicSnapshot>();
            int level = characteristic?.CurrentLevel ?? 0;

            return new TopPlayerDTO
            {
                PlayerName = snapshot.GetComponent<OwnershipSnapshot>()?.Name ?? string.Empty,
                PlayerDefinitionID = snapshot.DefinitionID,
                PlayerAppearance = mapper.Map<AppearanceInstanceDTO>(snapshot.GetComponent<AppearanceSnapshot>() ?? new AppearanceSnapshot()),
                CurrentLevel = level,
                Experience = MathF.Max(characteristic?.Experience ?? 0f, level), // old documents have no Experience
                CurrentMoney = type == TopPlayerType.Money ? snapshot.GetComponent<EconomicSnapshot>()?.CurrentMoney ?? 0 : null
            };
        }
        #endregion
    }
}
