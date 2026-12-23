using Contract.Enum.EntityDomain;

namespace Application.Feature.Game.Command
{
    public class CompleteTutorialStepCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public string UserID { get; }
        public TutorialStep Step { get; }
        #endregion

        public CompleteTutorialStepCommand(
            string userId,
            TutorialStep step)
        {
            UserID = userId;
            Step = step;
        }

        #region Methods
        #endregion
    }
}
