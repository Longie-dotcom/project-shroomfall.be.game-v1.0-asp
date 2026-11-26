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
        #endregion

        public OwnershipInstance(
            string userID,
            string personalRoomID,
            string name = "",
            DateTime? birthDate = null,
            Gender gender = Gender.Unspecified) : base(Guid.Empty)
        {
            UserID = userID;
            PersonalRoomID = personalRoomID;
            Name = name;
            BirthDate = birthDate;
            Gender = gender;
        }

        #region Methods
        public void UpdateOwnership(
            string name,
            DateTime birthDate,
            Gender gender)
        {
            name = name?.Trim() ?? string.Empty;
            if (name.Length == 0 || name.Length > MaxNameLength)
                throw new BadRequest(
                    DomainCode.OwnershipInstanceCode.NameInvalid,
                    $"Ownership update rejected for user '{UserID}'. Name must be 1-{MaxNameLength} characters. Length: {name.Length}");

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
        #endregion
    }
}
