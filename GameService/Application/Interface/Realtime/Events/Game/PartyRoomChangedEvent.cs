using Contract.DTO.Runtime.WorldDomain;

namespace Application.Interface.Realtime.Events.Game
{
    public class PartyRoomChangedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public string EntityInstanceID { get; }
        public RoomInstanceDTO Room { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public PartyRoomChangedEvent(
            string userId,
            string entityInstanceId,
            RoomInstanceDTO room)
        {
            UserID = userId;
            EntityInstanceID = entityInstanceId;
            Room = room;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
