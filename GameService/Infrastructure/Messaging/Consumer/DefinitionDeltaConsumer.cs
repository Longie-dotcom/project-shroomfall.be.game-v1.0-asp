using Application.Interface.Cache;
using Application.Interface.GrpcClient;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Design;
using Contract;
using Contract.DTO.Messaging;
using MassTransit;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Infrastructure.Messaging.Consumer
{
    public class DefinitionDeltaConsumer : IConsumer<DefinitionDeltaDTO>
    {
        #region Attributes
        private readonly ILogger<DefinitionDeltaConsumer> logger;
        private readonly ICacheProvider cacheProvider;
        private readonly IDefinitionGrpcClient definitionGrpcClient;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public DefinitionDeltaConsumer(
            ILogger<DefinitionDeltaConsumer> logger,
            ICacheProvider cacheProvider,
            IDefinitionGrpcClient definitionGrpcClient,
            IEventBus eventBus)
        {
            this.logger = logger;
            this.cacheProvider = cacheProvider;
            this.definitionGrpcClient = definitionGrpcClient;
            this.eventBus = eventBus;
        }

        #region Methods
        public async Task Consume(
            ConsumeContext<DefinitionDeltaDTO> context)
        {
            var delta = context.Message;
            var stopwatch = Stopwatch.StartNew();

            var result = await cacheProvider.ApplyDeltaAsync(delta);

            switch (result)
            {
                case DeltaResult.Applied:
                    // NOTIFY PLAYERS (broadcast on the next world tick, so connected clients refresh their meta)
                    eventBus.Publish(new DefinitionUpdatedEvent(Constraint.GLOBAL_DEFINITION_VERSION, delta.Version));
                    logger.LogInformation(
                        "Definition release {Version} applied in {ElapsedMs} ms ({Entities} entities, {Items} items, {Effects} effects, {Rooms} rooms changed).",
                        delta.Version, stopwatch.ElapsedMilliseconds,
                        delta.FullEntities ? "all" : delta.EntityIDs.Count.ToString(),
                        delta.FullItems ? "all" : delta.ItemIDs.Count.ToString(),
                        delta.FullEffects ? "all" : delta.EffectIDs.Count.ToString(),
                        delta.FullRooms ? "all" : delta.RoomIDs.Count.ToString());
                    break;

                case DeltaResult.AlreadyApplied:
                    logger.LogInformation("Definition release {Version} skipped: version {Loaded} is already loaded.", delta.Version, cacheProvider.Version);
                    break;

                case DeltaResult.VersionGap:
                    // A release was missed (lost publish, game restarted, non-global key): reload everything instead
                    logger.LogWarning(
                        "Definition release {Version} builds on {BaseVersion} but {Loaded} is loaded. Requesting a full resync.",
                        delta.Version, delta.BaseVersion, cacheProvider.Version);
                    await definitionGrpcClient.RequestFullResyncAsync(context.CancellationToken);
                    break;
            }
        }
        #endregion
    }
}
