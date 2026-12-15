namespace Application.Feature.Party.Command
{
    public class FetchMyPartyCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public FetchMyPartyCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
