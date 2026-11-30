namespace Application.Feature.Game.Command
{
    public class GetPlayerOwnerCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string PlayerInstanceID { get; }
        #endregion

        public GetPlayerOwnerCommand(
            string playerInstanceId)
        {
            PlayerInstanceID = playerInstanceId;
        }

        #region Methods
        #endregion
    }
}
