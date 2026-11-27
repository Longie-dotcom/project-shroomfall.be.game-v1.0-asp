namespace Application.Feature.Game.Command
{
    public class FetchNotificationsCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public FetchNotificationsCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
