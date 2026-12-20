using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Cache;
using Application.Interface.GrpcClient;
using AutoMapper;
using Contract.DTO.Abstraction;
using Contract.DTO.Definition.EntityDomain.Component;
using Contract.DTO.Feature.Design.Response;

namespace Application.Feature.Game.Handler
{
    public class UserRefreshHandler : IHandler<UserRefreshCommand, DefinitionSnapshotDTO?>
    {
        #region Attributes
        private readonly IVersionGrpcClient versionGrpcClient;
        private readonly IMapper mapper;
        private readonly ICacheProvider cacheProvider;
        #endregion

        #region Properties
        #endregion

        public UserRefreshHandler(
            IVersionGrpcClient versionGrpcClient,
            IMapper mapper,
            ICacheProvider cacheProvider)
        {
            this.versionGrpcClient = versionGrpcClient;
            this.mapper = mapper;
            this.cacheProvider = cacheProvider;
        }

        #region Methods
        public async Task<DefinitionSnapshotDTO?> Handle(
            UserRefreshCommand command)
        {
            var dto = command.DTO;

            // Get latest global definition version
            var current = await versionGrpcClient.RequestVersioningAsync();

            // No definition yet
            if (current == 0)
                return null;

            // Client already latest
            if (long.TryParse(dto.DefinitionVersion, out long clientVersion) && clientVersion == current)
                return null;

            // Return full snapshot
            return BuildDefinitionSnapshot(current);
        }

        public DefinitionSnapshotDTO BuildDefinitionSnapshot(
            long version)
        {
            // Copy each entity: adding to the cached one would stack duplicates on every refresh
            var entities = cacheProvider.Entity.GetAll()
                .Select(entity => new EntityDefinitionDTO
                {
                    Id = entity.Id,
                    Type = entity.Type,
                    Presentation = entity.Presentation,
                    Components = entity.Components
                        .Concat(new ComponentDefinitionDTO?[]
                        {
                            cacheProvider.Characteristic.GetByEntity(entity.Id),
                            cacheProvider.Inventory.GetByEntity(entity.Id)
                        })
                        .OfType<ComponentDefinitionDTO>()
                        .ToList()
                })
                .ToList();

            return new DefinitionSnapshotDTO
            {
                Version = version,
                Effects = cacheProvider.Effect.GetAll().ToList(),
                Items = cacheProvider.Item.GetAll().ToList(),
                Entities = entities,
                Rooms = cacheProvider.Room.GetAll().ToList(),
                Runs = cacheProvider.Run.GetAll().ToList(),
                RunLevels = cacheProvider.Run.GetAllLevels().ToList(),
                Locales = cacheProvider.Locale.GetAll().ToList()
            };
        }
        #endregion
    }
}