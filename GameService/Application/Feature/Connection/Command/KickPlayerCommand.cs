namespace Application.Feature.Connection.Command
{
    public class KickPlayerCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public string Reason { get; }
        #endregion

        public KickPlayerCommand(
            string userId,
            string reason)
        {
            UserID = userId;
            Reason = reason;
        }

        #region Methods
        #endregion
    }
}
