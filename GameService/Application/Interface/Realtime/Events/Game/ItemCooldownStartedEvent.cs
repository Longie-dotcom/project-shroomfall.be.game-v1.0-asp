namespace Application.Interface.Realtime.Events.Game
{
    public class ItemCooldownStartedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public string EntityInstanceID { get; }
        public string ItemInstanceID { get; }
        public float Duration { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public ItemCooldownStartedEvent(
            string entityInstanceId,
            string itemInstanceId,
            float duration)
        {
            EntityInstanceID = entityInstanceId;
            ItemInstanceID = itemInstanceId;
            Duration = duration;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}