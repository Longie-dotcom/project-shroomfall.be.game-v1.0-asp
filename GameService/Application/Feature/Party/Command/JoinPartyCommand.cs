namespace Application.Feature.Party.Command
{
    public class JoinPartyCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public string Code { get; }
        #endregion

        public JoinPartyCommand(
            string userId,
            string code)
        {
            UserID = userId;
            Code = code;
        }

        #region Methods
        #endregion
    }
}
