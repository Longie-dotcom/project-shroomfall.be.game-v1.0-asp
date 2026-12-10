namespace Application.Feature.Game.Command
{
    public class DestroyWorldObjectCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public string EntityInstanceID { get; }
        #endregion

        public DestroyWorldObjectCommand(
            string userId,
            string entityInstanceId)
        {
            UserID = userId;
            EntityInstanceID = entityInstanceId;
        }

        #region Methods
        #endregion
    }
}
