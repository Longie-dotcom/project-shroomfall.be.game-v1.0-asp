using Application.Interface.Cache;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Design;
using Contract;
using Contract.DTO.Messaging;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Messaging.Consumer
{
    public class DefinitionCacheConsumer : IConsumer<DefinitionCacheDTO>
    {
        #region Attributes
        private readonly ILogger<DefinitionCacheConsumer> logger;
        private readonly ICacheProvider cacheProvider;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public DefinitionCacheConsumer(
            ILogger<DefinitionCacheConsumer> logger,
            ICacheProvider cacheProvider,
            IEventBus eventBus)
        {
            this.logger = logger;
            this.cacheProvider = cacheProvider;
            this.eventBus = eventBus;
        }

        #region Methods
        public async Task Consume(
            ConsumeContext<DefinitionCacheDTO> context)
        {
            var message = context.Message;

            // LOAD CACHE
            await cacheProvider.LoadAllAsync(message);

            // NOTIFY PLAYERS (broadcast on the next world tick, so connected clients refresh their meta)
            eventBus.Publish(new DefinitionUpdatedEvent(Constraint.GLOBAL_DEFINITION_VERSION, message.Version));

            logger.LogInformation("--------- Definition cache reloaded successfully! ---------");
        }
        #endregion
    }
}
