namespace Application.Feature.Game.Command
{
    public class FinishTutorialLandCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public FinishTutorialLandCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
