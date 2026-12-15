using Domain.Runtime.WorldDomain.Spatial;

namespace Application.Interface.Realtime.Events.Admin
{
    public class RoomSyncChangedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public RoomSpatial RoomSpatial { get; }
        public bool IsLoaded { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public RoomSyncChangedEvent(
            RoomSpatial roomSpatial,
            bool isLoaded)
        {
            RoomSpatial = roomSpatial;
            IsLoaded = isLoaded;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}