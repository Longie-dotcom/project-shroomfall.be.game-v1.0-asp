namespace Application.Feature.Game.Command
{
    public class FetchChatsCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public FetchChatsCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
