namespace Application.Feature.Party.Command
{
    public class StartPartyRunCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public StartPartyRunCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
