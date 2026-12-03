using Application.Interface.Cache;
using Application.Service.WorldService.Creation;
using Contract.Enum.WorldDomain;

namespace Application.Service.WorldService
{
    public class BootstrapService
    {
        #region Attributes
        private readonly InitializationService initializationService;
        private readonly ICacheProvider cacheProvider;
        #endregion

        #region Properties
        #endregion

        public BootstrapService(
            InitializationService initializationService,
            ICacheProvider cacheProvider)
        {
            this.initializationService = initializationService;
            this.cacheProvider = cacheProvider;
        }

        #region Methods
        public async Task LoadAsync()
        {
            // Every public room definition is a permanent hub, spawned under its own definition ID
            foreach (var hub in cacheProvider.Room.GetAll().Where(room => room.Type == RoomType.PublicSpace))
            {
                initializationService.InitializeRoom(
                    hub.Id,
                    hub.Id,
                    RoomLifecyclePolicy.Permanent,
                    null);
            }
        }
        #endregion
    }
}