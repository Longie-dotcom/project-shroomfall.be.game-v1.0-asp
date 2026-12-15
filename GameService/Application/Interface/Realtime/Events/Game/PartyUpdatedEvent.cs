using Contract.DTO.Feature.Party.Response;

namespace Application.Interface.Realtime.Events.Game
{
    public class PartyUpdatedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        // Recipients and payload are taken when the event is raised: the party keeps changing before the bus drains
        public IReadOnlyList<string> UserIDs { get; }
        public PartyDTO Party { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public PartyUpdatedEvent(
            IReadOnlyList<string> userIds,
            PartyDTO party)
        {
            UserIDs = userIds;
            Party = party;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
