using Application.Feature.Abstraction;
using Application.Feature.Game.Command;
using Application.Interface.Realtime.Managers;
using Application.Service.WorldService;
using Contract.Enum.EntityDomain;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using ResponseCode;

namespace Application.Feature.Game.Handler
{
    public class CompleteTutorialStepHandler : IHandler<CompleteTutorialStepCommand>
    {
        #region Attributes
        private readonly ISessionManager sessionManager;
        private readonly TutorialService tutorialService;
        #endregion

        #region Properties
        #endregion

        public CompleteTutorialStepHandler(
            ISessionManager sessionManager,
            TutorialService tutorialService)
        {
            this.sessionManager = sessionManager;
            this.tutorialService = tutorialService;
        }

        #region Methods
        public Task Handle(
            CompleteTutorialStepCommand command)
        {
            var (player, ownership) = tutorialService.GetPlayer(sessionManager, command.UserID);

            // A step already behind the player is a harmless retry; one ahead of them would skip the tutorial
            if (command.Step is TutorialStep.BoardBoat or TutorialStep.BackHome || ownership.TutorialStep < command.Step)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.TutorialStepInvalid,
                    $"User {command.UserID} cannot complete tutorial step {command.Step} while on {ownership.TutorialStep}");

            if (command.Step == TutorialStep.DefeatEnemies
                && ownership.TutorialStep == TutorialStep.DefeatEnemies
                && tutorialService.HasCreatures(player.GetComponent<TransformInstance>()!.RoomSpatialID))
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.TutorialEnemiesRemaining,
                    $"User {command.UserID} still has creatures left in the tutorial land");

            ownership.CompleteTutorialStep(command.Step);
            return Task.CompletedTask;
        }
        #endregion
    }
}
