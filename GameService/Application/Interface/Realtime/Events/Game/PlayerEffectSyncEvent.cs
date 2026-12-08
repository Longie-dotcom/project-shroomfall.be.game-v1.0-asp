using Application.Interface.Realtime.Events;
using Domain.Runtime.EntityDomain.Component;

namespace Application.Interface.Realtime.Events.Game
{
    public class PlayerEffectSyncEvent : IEvent
    {
        #region Attributes
        #endregion

        #region Properties
        public string EntityInstanceID { get; }
        public EffectContainerInstance EffectContainerInstance { get; }
        public DateTime OccurredAt { get; }
        #endregion

        public PlayerEffectSyncEvent(
            string entityInstanceId,
            EffectContainerInstance effectContainerInstance)
        {
            EntityInstanceID = entityInstanceId;
            EffectContainerInstance = effectContainerInstance;
            OccurredAt = DateTime.UtcNow;
        }

        #region Methods
        #endregion
    }
}
