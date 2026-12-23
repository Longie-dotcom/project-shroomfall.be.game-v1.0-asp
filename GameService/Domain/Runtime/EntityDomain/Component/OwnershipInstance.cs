using Contract.Enum.EntityDomain;
using Domain.Abstraction;
using Domain.DomainException;
using ResponseCode;

namespace Domain.Runtime.EntityDomain.Component
{
    public class OwnershipInstance : ComponentInstance
    {
        #region Attributes
        public const int MaxNameLength = 20;
        #endregion

        #region Properties
        public string UserID { get; }
        public string PersonalRoomID { get; }
        public string Name { get; private set; }
        public DateTime? BirthDate { get; private set; }
        public Gender Gender { get; private set; }
        public DateTime? CreatedAt { get; private set; }
        public DateTime? LastLoadedAt { get; private set; }
        public DateTime? LastSavedAt { get; private set; }
        public TutorialStep TutorialStep { get; private set; }
        #endregion

        public OwnershipInstance(
            string userID,
            string personalRoomID,
            string name = "",
            DateTime? birthDate = null,
            Gender gender = Gender.Unspecified,
            DateTime? createdAt = null,
            DateTime? lastLoadedAt = null,
            DateTime? lastSavedAt = null,
            TutorialStep tutorialStep = TutorialStep.Done) : base(Guid.Empty)
        {
            UserID = userID;
            PersonalRoomID = personalRoomID;
            Name = name;
            BirthDate = birthDate;
            Gender = gender;
            CreatedAt = createdAt;
            LastLoadedAt = lastLoadedAt;
            LastSavedAt = lastSavedAt;
            TutorialStep = tutorialStep;
        }

        #region Methods
        public void UpdateOwnership(
            string name,
            DateTime birthDate,
            Gender gender)
        {
            name = ValidateName(name);

            // Only the calendar date matters; the time part is dropped
            var date = birthDate.Date;
            if (date > DateTime.UtcNow.Date || date.Year < 1900)
                throw new BadRequest(
                    DomainCode.OwnershipInstanceCode.BirthDateInvalid,
                    $"Ownership update rejected for user '{UserID}'. Birth date must be between 1900 and today. Value: {date:yyyy-MM-dd}");

            if (!System.Enum.IsDefined(typeof(Gender), gender))
                throw new BadRequest(
                    DomainCode.OwnershipInstanceCode.GenderInvalid,
                    $"Ownership update rejected for user '{UserID}'. Unknown gender value: {(int)gender}");

            Name = name;
            BirthDate = DateTime.SpecifyKind(date, DateTimeKind.Utc);
            Gender = gender;
        }

        public void InitializeNew(
            string name,
            DateTime createdAt,
            bool playsTutorial = false)
        {
            Name = ValidateName(name);
            CreatedAt = createdAt;
            TutorialStep = playsTutorial ? TutorialStep.Story : TutorialStep.Done;
        }

        public bool CompleteTutorialStep(
            TutorialStep step)
        {
            if (TutorialStep != step || step == TutorialStep.Done)
                return false;

            TutorialStep = step + 1;
            return true;
        }

        public void MarkLoaded(
            DateTime loadedAt)
        {
            LastLoadedAt = loadedAt;
        }

        public void MarkSaved(
            DateTime savedAt)
        {
            LastSavedAt = savedAt;
        }

        private string ValidateName(
            string? name)
        {
            name = name?.Trim() ?? string.Empty;
            if (name.Length == 0 || name.Length > MaxNameLength)
                throw new BadRequest(
                    DomainCode.OwnershipInstanceCode.NameInvalid,
                    $"Ownership update rejected for user '{UserID}'. Name must be 1-{MaxNameLength} characters. Length: {name.Length}");

            return name;
        }
        #endregion
    }
}
