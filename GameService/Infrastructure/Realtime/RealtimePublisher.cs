using Application.Interface.Realtime;
using Contract;
using Contract.DTO.Feature.Admin.Command;
using Contract.DTO.Feature.Admin.Response;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Feature.Design.Response;
using Contract.DTO.Feature.Game.Command;
using Contract.DTO.Feature.Game.Response;
using Contract.DTO.Feature.Party.Response;
using Contract.DTO.Runtime.EntityDomain.Component;
using Microsoft.AspNetCore.SignalR;

namespace Infrastructure.Realtime
{
    public class RealtimePublisher : IRealtimePublisher
    {
        #region Attributes
        private readonly IHubContext<GameHub> gameHub;
        private readonly IHubContext<AdminHub> adminHub;
        #endregion

        #region Properties
        #endregion

        public RealtimePublisher(
            IHubContext<GameHub> gameHub,
            IHubContext<AdminHub> adminHub)
        {
            this.gameHub = gameHub;
            this.adminHub = adminHub;
        }

        #region Methods
        // ─────────────────────────────
        // Movement (broadcast to room)
        // ─────────────────────────────
        public Task SendEntityActed(
            string roomId,
            EntityActedDTO payload)
        {
            return gameHub.Clients
                .Group(roomId)
                .SendAsync(NetworkMethod.OnEntityActed, payload);
        }

        // ─────────────────────────────
        // Vitals & Attributes
        // ─────────────────────────────
        public Task SendEntityVitalChanged(
            string roomId,
            EntityVitalChangedDTO payload)
        {
            return gameHub.Clients
                .Group(roomId)
                .SendAsync(NetworkMethod.OnEntityVitalChanged, payload);
        }

        // ─────────────────────────────
        // State Synchronization (heavy)
        // ─────────────────────────────
        public Task SendPlayerCharacteristicSync(
            string connectionId,
            CharacteristicInstanceDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnPlayerCharacteristicSync, payload);
        }

        public Task SendPlayerEffectSync(
            string connectionId,
            EffectContainerInstanceDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnPlayerEffectSync, payload);
        }

        public Task SendInventoryItemChanged(
            string connectionId,
            InventoryItemChangedDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnInventoryItemChanged, payload);
        }

        public Task SendItemCooldownStarted(
            string connectionId,
            ItemCooldownStartedDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnItemCooldownStarted, payload);
        }

        public Task SendInventoryCleared(
            string connectionId)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnInventoryCleared);
        }

        public Task SendPlayerBanned(
            string connectionId,
            string reason)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnPlayerBanned, reason);
        }

        public Task SendEconomicUpdated(
            string connectionId,
            EconomicUpdateDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnEconomicUpdated, payload);
        }

        public Task SendPlayerRespawned(
            string connectionId,
            SaveGameDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnPlayerRespawned, payload);
        }

        public Task SendExperienceChanged(
            string connectionId,
            ExperienceChangedDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnExperienceChanged, payload);
        }

        public Task SendPartyUpdated(
            string connectionId,
            PartyDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnPartyUpdated, payload);
        }

        public Task SendPendingPartiesUpdated(
            IReadOnlyList<PartyDTO> payload)
        {
            return gameHub.Clients
                .All
                .SendAsync(NetworkMethod.OnPendingPartiesUpdated, payload);
        }

        public Task SendPartyRemoved(
            string connectionId,
            PartyRemovedDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnPartyRemoved, payload);
        }

        public Task SendPartyRoomChanged(
            string connectionId,
            SaveGameDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnPartyRoomChanged, payload);
        }

        public Task SendQuestProgressUpdated(
            string connectionId,
            QuestProgressInstanceDTO payload)
        {
            return gameHub.Clients
                .Client(connectionId)
                .SendAsync(NetworkMethod.OnQuestProgressUpdated, payload);
        }

        // ─────────────────────────────
        // Spawn & Despawn (broadcast to room)
        // ─────────────────────────────
        public Task SendEntitySpawned(
            string roomId,
            EntitySpawnedDTO payload)
        {
            return gameHub.Clients
                .Group(roomId)
                .SendAsync(NetworkMethod.OnEntitySpawned, payload);
        }

        public Task SendEntityDespawned(
            string roomId, 
            string entityId)
        {
            return gameHub.Clients
                .Group(roomId)
                .SendAsync(NetworkMethod.OnEntityDespawned, entityId);
        }

        // ─────────────────────────────
        // Appearance Changed
        // ─────────────────────────────
        public Task SendEntityAppearanceChanged(
            string roomId,
            EntityAppearanceChangedDTO appearanceChanged)
        {
            return gameHub.Clients
                .Group(roomId)
                .SendAsync(NetworkMethod.OnEntityAppearanceChanged, appearanceChanged);
        }

        // ─────────────────────────────
        // Chat (broadcast)
        // ─────────────────────────────
        public Task SendMessageChatted(
            ChatDTO chat)
        {
            return gameHub.Clients
                .All
                .SendAsync(NetworkMethod.OnMessageChatted, chat);
        }

        // ─────────────────────────────
        // Notification (broadcast)
        // ─────────────────────────────
        public Task SendNotificationPushed(
            NotificationDTO notification)
        {
            return gameHub.Clients
                .All
                .SendAsync(NetworkMethod.OnNotificationPushed, notification);
        }

        // ─────────────────────────────
        // Ownership Changed
        // ─────────────────────────────
        public Task SendEntityOwnershipChanged(
            string roomId,
            EntityOwnershipChangedDTO ownershipChanged)
        {
            return gameHub.Clients
                .Group(roomId)
                .SendAsync(NetworkMethod.OnEntityOwnershipChanged, ownershipChanged);
        }

        // ─────────────────────────────
        // Definition update (broadcast)
        // ─────────────────────────────
        public Task SendDefinitionUpdated(
            UpdateDefinitionNotificationDTO notification)
        {
            return gameHub.Clients
                .All
                .SendAsync(NetworkMethod.OnDefinitionUpdated, notification);
        }

        // ─────────────────────────────
        // Telemetry
        // ─────────────────────────────
        public Task SendTelemetryAlert(
            TelemetryEventDTO payload)
        {
            return adminHub.Clients
                .Group(Constraint.ADMIN_REALTIME_GROUP)
                .SendAsync(NetworkMethod.OnTelemetrySended, payload);
        }

        // ─────────────────────────────
        // Admin Dashboard Updates
        // ─────────────────────────────
        public Task SendRoomStateChanged(
            RoomStateChangedDTO payload)
        {
            return adminHub.Clients
                .Group(Constraint.ADMIN_REALTIME_GROUP)
                .SendAsync(NetworkMethod.OnRoomStateChanged, payload);
        }

        public Task SendRoomSyncChanged(
            RoomSyncChangedDTO payload)
        {
            return adminHub.Clients
                .Group(Constraint.ADMIN_REALTIME_GROUP)
                .SendAsync(NetworkMethod.OnRoomSyncChanged, payload);
        }

        public Task SendUserConnectionChanged(
            UserConnectionChangedDTO payload)
        {
            return adminHub.Clients
                .Group(Constraint.ADMIN_REALTIME_GROUP)
                .SendAsync(NetworkMethod.OnUserConnectionChanged, payload);
        }

        public Task SendUserSessionChanged(
            UserSessionChangedDTO payload)
        {
            return adminHub.Clients
                .Group(Constraint.ADMIN_REALTIME_GROUP)
                .SendAsync(NetworkMethod.OnUserSessionChanged, payload);
        }
        #endregion
    }
}