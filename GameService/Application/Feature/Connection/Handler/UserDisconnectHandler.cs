using System.Collections.Concurrent;
using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Realtime.Managers;
using Contract;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Application.Feature.Connection.Handler
{
    public class UserDisconnectHandler : IHandler<UserDisconnectCommand>
    {
        #region Attributes
        private static readonly TimeSpan SessionUnloadGrace = TimeSpan.FromSeconds(Constraint.SESSION_UNLOAD_GRACE_SECONDS); // Longer than the client's reconnect window, so a network blip keeps the player

        // Static: handlers are scoped, but a grace timer outlives the scope. Holds each user's latest timer token,
        // so an older timer never unloads a player whose newer disconnect is still inside its own grace window
        private static readonly ConcurrentDictionary<string, long> pendingUnloads = new();
        private static long unloadTokenSeed;

        private readonly IConnectionManager connectionManager;
        private readonly IServiceScopeFactory scopeFactory;
        private readonly ILogger<UserDisconnectHandler> logger;
        #endregion

        #region Properties
        #endregion

        public UserDisconnectHandler(
            IConnectionManager connectionManager,
            IServiceScopeFactory scopeFactory,
            ILogger<UserDisconnectHandler> logger)
        {
            this.connectionManager = connectionManager;
            this.scopeFactory = scopeFactory;
            this.logger = logger;
        }

        #region Methods
        public Task Handle(
            UserDisconnectCommand command)
        {
            // A replaced (stale) connection leaving cannot orphan the player; only the live one starts the grace timer
            if (!connectionManager.Remove(command.UserID, command.ConnectionID))
                return Task.CompletedTask;

            var token = Interlocked.Increment(ref unloadTokenSeed);
            pendingUnloads[command.UserID] = token;

            // Not awaited: the hub call must return now, the unload runs after the grace in its own scope
            _ = UnloadSessionAfterGrace(command.UserID, token, connectionManager, scopeFactory, logger);

            return Task.CompletedTask;
        }

        // Static: only singletons are captured, since this handler's scope is disposed before the timer fires
        private static async Task UnloadSessionAfterGrace(
            string userId,
            long token,
            IConnectionManager connectionManager,
            IServiceScopeFactory scopeFactory,
            ILogger logger)
        {
            try
            {
                await Task.Delay(SessionUnloadGrace);

                // A newer disconnect owns the unload now
                if (!pendingUnloads.TryGetValue(userId, out var latest) || latest != token)
                    return;

                pendingUnloads.TryRemove(new KeyValuePair<string, long>(userId, token));

                // Reconnected in time: keep the session
                if (connectionManager.Get(userId) != null)
                    return;

                using var scope = scopeFactory.CreateScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
                await dispatcher.Send<UnloadSessionCommand>(new UnloadSessionCommand(userId));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to unload session for disconnected user {UserId}", userId);
            }
        }
        #endregion
    }
}
