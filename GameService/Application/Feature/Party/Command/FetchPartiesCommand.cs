namespace Application.Feature.Party.Command
{
    public class FetchPartiesCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public FetchPartiesCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
