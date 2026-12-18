namespace Application.Feature.Connection.Command
{
    public class ResyncSessionCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public ResyncSessionCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
