using Application.Interface.Realtime.Events;
using Contract.DTO.Runtime.EntityDomain.Component;

namespace Application.Interface.Realtime.Events.Game
{
    public class EntityOwnershipChangedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public string EntityInstanceID { get; }
        public string RoomSpatialID { get; }
        public OwnershipInstanceDTO Ownership { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public EntityOwnershipChangedEvent(
            string entityInstanceId,
            string roomSpatialId,
            OwnershipInstanceDTO ownership)
        {
            EntityInstanceID = entityInstanceId;
            RoomSpatialID = roomSpatialId;
            Ownership = ownership;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
