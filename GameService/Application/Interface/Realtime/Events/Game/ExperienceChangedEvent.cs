namespace Application.Interface.Realtime.Events.Game
{
    public class ExperienceChangedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public string EntityInstanceID { get; }
        public float Experience { get; }
        public int Level { get; }
        public bool LeveledUp { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public ExperienceChangedEvent(
            string entityInstanceId,
            float experience,
            int level,
            bool leveledUp)
        {
            EntityInstanceID = entityInstanceId;
            Experience = experience;
            Level = level;
            LeveledUp = leveledUp;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
