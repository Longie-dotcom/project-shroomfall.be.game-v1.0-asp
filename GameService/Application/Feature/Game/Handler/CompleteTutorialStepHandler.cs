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
        private readonly WorldContext worldContext;
        #endregion

        #region Properties
        #endregion

        public CompleteTutorialStepHandler(
            ISessionManager sessionManager,
            WorldContext worldContext)
        {
            this.sessionManager = sessionManager;
            this.worldContext = worldContext;
        }

        #region Methods
        public Task Handle(
            CompleteTutorialStepCommand command)
        {
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (playerInstanceId == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.TutorialSessionNotFound,
                    $"Session missing for user ID: {command.UserID}");

            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.TutorialPlayerInstanceNotFound,
                    $"Player runtime instance missing for ID: {playerInstanceId}");

            var ownership = player.GetComponent<OwnershipInstance>();
            if (ownership == null)
                throw new InternalException(
                    ApplicationCode.GameHandlerCode.TutorialOwnershipMissing,
                    $"Player {playerInstanceId} has no OwnershipInstance");

            // A step already behind the player is a harmless retry; one ahead of them would skip the tutorial
            if (command.Step is not (TutorialStep.Story or TutorialStep.Move or TutorialStep.MeetOldMan) || ownership.TutorialStep < command.Step)
                throw new BadRequest(
                    ApplicationCode.GameHandlerCode.TutorialStepInvalid,
                    $"User {command.UserID} cannot complete tutorial step {command.Step} while on {ownership.TutorialStep}");

            ownership.CompleteTutorialStep(command.Step);
            return Task.CompletedTask;
        }
        #endregion
    }
}
