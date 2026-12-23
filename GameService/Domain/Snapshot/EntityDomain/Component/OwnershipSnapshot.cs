using Contract.Enum.EntityDomain;
using Domain.Abstraction;

namespace Domain.Snapshot.EntityDomain.Component
{
    public class OwnershipSnapshot : ComponentSnapshot
    {
        public string UserID { get; set; } = string.Empty;
        public string PersonalRoomID { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public DateTime? BirthDate { get; set; }
        public Gender Gender { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? LastLoadedAt { get; set; }
        public DateTime? LastSavedAt { get; set; }
        public TutorialStep? TutorialStep { get; set; }
    }
}