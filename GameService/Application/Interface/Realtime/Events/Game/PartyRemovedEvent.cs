namespace Application.Interface.Realtime.Events.Game
{
    public class PartyRemovedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public string Code { get; }
        public string Reason { get; } // left | kicked | wiped | cleared | disbanded
        public DateTime OccurredAt { get; }
        #endregion

        public PartyRemovedEvent(
            string userId,
            string code,
            string reason)
        {
            UserID = userId;
            Code = code;
            Reason = reason;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
