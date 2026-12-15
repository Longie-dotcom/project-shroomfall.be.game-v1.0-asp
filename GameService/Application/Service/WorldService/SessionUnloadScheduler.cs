using System.Collections.Concurrent;
using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Interface.Realtime.Managers;
using Contract;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Application.Service.WorldService
{
    public class SessionUnloadScheduler
    {
        #region Attributes
        private static readonly TimeSpan SessionUnloadGrace = TimeSpan.FromSeconds(Constraint.SESSION_UNLOAD_GRACE_SECONDS); // Longer than the client's reconnect window, so a network blip keeps the player
        private readonly ConcurrentDictionary<string, long> pendingUnloads = new(); // Each user's latest timer token, so an older timer never unloads a player whose newer disconnect is still inside its own grace window
        private long unloadTokenSeed;

        private readonly IConnectionManager connectionManager;
        private readonly IServiceScopeFactory scopeFactory;
        private readonly ILogger<SessionUnloadScheduler> logger;
        #endregion

        #region Properties
        #endregion

        public SessionUnloadScheduler(
            IConnectionManager connectionManager,
            IServiceScopeFactory scopeFactory,
            ILogger<SessionUnloadScheduler> logger)
        {
            this.connectionManager = connectionManager;
            this.scopeFactory = scopeFactory;
            this.logger = logger;
        }

        #region Methods
        public void Schedule(
            string userId)
        {
            var token = Interlocked.Increment(ref unloadTokenSeed);
            pendingUnloads[userId] = token;

            // Not awaited: the caller (a hub call) must return now, the unload runs after the grace in its own scope
            _ = UnloadAfterGraceAsync(userId, token);
        }

        private async Task UnloadAfterGraceAsync(
            string userId,
            long token)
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
