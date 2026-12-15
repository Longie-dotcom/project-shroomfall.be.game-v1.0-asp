namespace Application.Feature.Party.Command
{
    public class LeavePartyCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public LeavePartyCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
