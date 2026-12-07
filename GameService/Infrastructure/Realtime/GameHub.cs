using Application.Feature.Abstraction;
using Application.Feature.Connection.Command;
using Application.Feature.Game.Command;
using Contract;
using Contract.DTO.Feature.Game.Command;
using Contract.Enum.IdentityDomain;
using Microsoft.AspNetCore.Authorization;
using Application.Interface.Realtime.Managers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Realtime
{
    [Authorize(Roles = nameof(Role.Player) + "," + nameof(Role.Admin) + "," + nameof(Role.Designer))]
    public class GameHub : Hub
    {
        #region Attributes
        private static readonly TimeSpan SessionUnloadGrace = TimeSpan.FromSeconds(60); // Longer than the Unity client's automatic reconnect window (0 + 2 + 10 + 30 s), so a network blip keeps the player

        private readonly IDispatcher dispatcher;
        private readonly IConnectionManager connectionManager;
        private readonly IServiceScopeFactory scopeFactory;
        private readonly ILogger<GameHub> logger;
        #endregion

        #region Properties
        #endregion

        public GameHub(
            IDispatcher dispatcher,
            IConnectionManager connectionManager,
            IServiceScopeFactory scopeFactory,
            ILogger<GameHub> logger)
        {
            this.dispatcher = dispatcher;
            this.connectionManager = connectionManager;
            this.scopeFactory = scopeFactory;
            this.logger = logger;
        }

        #region Methods
        public override async Task OnConnectedAsync()
        {
            var (userId, connectionId) = HubContextValidator.GetValidatedContext(this);

            await dispatcher.Send<UserConnectCommand>(
                new UserConnectCommand(userId, connectionId)
            );

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(
            Exception? exception)
        {
            var (userId, connectionId) = HubContextValidator.GetValidatedContext(this);
            var wasCurrent = connectionManager.Get(userId) == connectionId;

            await dispatcher.Send<UserDisconnectCommand>(
                new UserDisconnectCommand(userId, connectionId)
            );

            // Only the user's live connection leaving can orphan their player; a replaced one cannot
            if (wasCurrent)
                _ = UnloadSessionAfterGrace(userId, connectionManager, scopeFactory, logger);

            await base.OnDisconnectedAsync(exception);
        }

        // Static: the hub instance is disposed once OnDisconnectedAsync returns, so only singletons are captured
        private static async Task UnloadSessionAfterGrace(
            string userId,
            IConnectionManager connectionManager,
            IServiceScopeFactory scopeFactory,
            ILogger logger)
        {
            try
            {
                await Task.Delay(SessionUnloadGrace);

                // Reconnected in time: keep the session
                if (connectionManager.Get(userId) != null)
                    return;

                using var scope = scopeFactory.CreateScope();
                var scopedDispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
                await scopedDispatcher.Send<UnloadSessionCommand>(new UnloadSessionCommand(userId));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to unload session for disconnected user {UserId}", userId);
            }
        }

        [HubMethodName(NetworkMethod.Move)]
        public async Task Move(
            MoveDTO dto)
        {
            var (userId, connectionId) = HubContextValidator.GetValidatedContext(this);

            await dispatcher.Send<MoveCommand>(
                new MoveCommand(userId, dto)
            );
        }

        [HubMethodName(NetworkMethod.Chat)]
        public async Task Chat(
            ChatDTO dto)
        {
            var (userId, connectionId) = HubContextValidator.GetValidatedContext(this);

            await dispatcher.Send<ChatCommand>(
                new ChatCommand(userId, dto)
            );
        }
        #endregion
    }
}