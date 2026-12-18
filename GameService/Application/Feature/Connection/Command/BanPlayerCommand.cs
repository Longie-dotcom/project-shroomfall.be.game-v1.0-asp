namespace Application.Feature.Connection.Command
{
    public class BanPlayerCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public string Reason { get; }
        #endregion

        public BanPlayerCommand(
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
