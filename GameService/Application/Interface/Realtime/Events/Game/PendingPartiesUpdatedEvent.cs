using Contract.DTO.Feature.Party.Response;

namespace Application.Interface.Realtime.Events.Game
{
    public class PendingPartiesUpdatedEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public IReadOnlyList<PartyDTO> Parties { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public PendingPartiesUpdatedEvent(
            IReadOnlyList<PartyDTO> parties)
        {
            Parties = parties;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
