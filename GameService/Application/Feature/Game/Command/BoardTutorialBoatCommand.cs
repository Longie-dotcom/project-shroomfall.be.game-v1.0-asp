namespace Application.Feature.Game.Command
{
    public class BoardTutorialBoatCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        #endregion

        public BoardTutorialBoatCommand(
            string userId)
        {
            UserID = userId;
        }

        #region Methods
        #endregion
    }
}
