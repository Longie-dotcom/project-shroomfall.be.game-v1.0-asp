namespace Application.Feature.Party.Command
{
    public class KickPartyMemberCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public string TargetUserID { get; }
        #endregion

        public KickPartyMemberCommand(
            string userId,
            string targetUserId)
        {
            UserID = userId;
            TargetUserID = targetUserId;
        }

        #region Methods
        #endregion
    }
}
