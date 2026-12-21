using Contract.DTO.Feature.Admin.Response;
using Contract.DTO.Feature.Admin.Command;
using Contract.DTO.Feature.Connection.Response;
using Contract.DTO.Feature.Design.Response;
using Contract.DTO.Feature.Game.Command;
using Contract.DTO.Feature.Game.Response;
using Contract.DTO.Feature.Party.Response;
using Contract.DTO.Runtime.EntityDomain.Component;

namespace Application.Interface.Realtime
{
    public interface IRealtimePublisher
    {
        // ─────────────────────────────
        // Acted (high frequency)
        // ─────────────────────────────
        Task SendEntityActed(
            string roomSpatialId, 
            EntityActedDTO payload);

        // ─────────────────────────────
        // Vitals & Attributes
        // ─────────────────────────────
        Task SendEntityVitalChanged(
            string roomSpatialId,
            EntityVitalChangedDTO payload);

        // ─────────────────────────────
        // State Synchronization (heavy)
        // ─────────────────────────────
        Task SendPlayerCharacteristicSync(
            string connectionId,
            CharacteristicInstanceDTO payload);

        Task SendPlayerEffectSync(
            string connectionId,
            EffectContainerInstanceDTO payload);

        Task SendInventoryItemChanged(
            string connectionId,
            InventoryItemChangedDTO payload);

        Task SendItemCooldownStarted(
            string connectionId,
            ItemCooldownStartedDTO payload);

        Task SendInventoryCleared(
            string connectionId);

        Task SendEconomicUpdated(
            string connectionId,
            EconomicUpdateDTO payload);

        Task SendPlayerRespawned(
            string connectionId,
            SaveGameDTO payload);

        Task SendQuestProgressUpdated(
            string connectionId,
            QuestProgressInstanceDTO payload);

        Task SendPlayerBanned(
            string connectionId,
            string reason);

        Task SendExperienceChanged(
            string connectionId,
            ExperienceChangedDTO payload);

        // ─────────────────────────────
        // Party
        // ─────────────────────────────
        Task SendPartyUpdated(
            string connectionId,
            PartyDTO payload);

        Task SendPendingPartiesUpdated(
            IReadOnlyList<PartyDTO> payload);

        Task SendPartyRemoved(
            string connectionId,
            PartyRemovedDTO payload);

        Task SendPartyRoomChanged(
            string connectionId,
            SaveGameDTO payload);

        // ─────────────────────────────
        // Lifecycle (spawn / despawn)
        // ─────────────────────────────
        Task SendEntitySpawned(
            string roomSpatialId,
            EntitySpawnedDTO payload);
        Task SendEntityDespawned(
            string roomSpatialId, 
            string entityId);

        // ─────────────────────────────
        // Appearance (changed) 
        // ─────────────────────────────
        Task SendEntityAppearanceChanged(
            string roomSpatialId,
            EntityAppearanceChangedDTO appearanceChanged);

        // ─────────────────────────────
        // Chat (broadcast to every player)
        // ─────────────────────────────
        Task SendMessageChatted(
            ChatDTO chat);

        // ─────────────────────────────
        // Notification (broadcast to every player)
        // ─────────────────────────────
        Task SendNotificationPushed(
            NotificationDTO notification);

        // ─────────────────────────────
        // Ownership (changed)
        // ─────────────────────────────
        Task SendEntityOwnershipChanged(
            string roomSpatialId,
            EntityOwnershipChangedDTO ownershipChanged);

        // ─────────────────────────────
        // Definition Update Notification
        // ─────────────────────────────
        Task SendDefinitionUpdated(
            UpdateDefinitionNotificationDTO notification);

        // ─────────────────────────────
        // Telemetry
        // ─────────────────────────────
        Task SendTelemetryAlert(
            TelemetryEventDTO payload);

        // ─────────────────────────────
        // Admin Dashboard Updates
        // ─────────────────────────────
        Task SendRoomStateChanged(
            RoomStateChangedDTO payload);
        Task SendRoomSyncChanged(
            RoomSyncChangedDTO payload);
        Task SendUserConnectionChanged(
            UserConnectionChangedDTO payload);
        Task SendUserSessionChanged(
            UserSessionChangedDTO payload);
    }
}