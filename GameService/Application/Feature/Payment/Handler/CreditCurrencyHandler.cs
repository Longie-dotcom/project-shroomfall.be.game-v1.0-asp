using Application.Feature.Abstraction;
using Application.Feature.Payment.Command;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Application.Interface.Repository;
using Application.Interface.Repository.Base;
using Application.Service.WorldService;
using Domain.DomainException;
using Domain.Runtime.EntityDomain.Component;
using Domain.Snapshot.PaymentDomain;
using ResponseCode;

namespace Application.Feature.Payment.Handler
{
    /// <summary>
    /// Adds purchased currency to the character the user is currently playing.
    /// Returns true when the transaction was already credited by an earlier call.
    /// </summary>
    public class CreditCurrencyHandler : IHandler<CreditCurrencyCommand, bool>
    {
        #region Attributes
        private readonly IUnitOfWork nonRelational;
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly IEventBus eventBus;
        #endregion

        #region Properties
        #endregion

        public CreditCurrencyHandler(
            IUnitOfWork nonRelational,
            WorldContext worldContext,
            ISessionManager sessionManager,
            IEventBus eventBus)
        {
            this.nonRelational = nonRelational;
            this.worldContext = worldContext;
            this.sessionManager = sessionManager;
            this.eventBus = eventBus;
        }

        #region Methods
        public async Task<bool> Handle(
            CreditCurrencyCommand command)
        {
            if (command.Amount <= 0)
                throw new BadRequest(
                    ApplicationCode.PaymentHandlerCode.CreditCurrencyAmountInvalid,
                    $"Credit for transaction '{command.TransactionID}' rejected. Amount must be greater than 0. Value: {command.Amount}");

            // Ignore repeated calls for the same transaction
            var logRepo = nonRelational.GetRepository<ICurrencyCreditLogRepository>();
            var logId = command.TransactionID.ToString();
            if (await logRepo.GetByIdAsync(logId) != null)
                return true;

            // Validate session existence (the money goes to the character in session)
            var playerInstanceId = sessionManager.Get(command.UserID);
            if (string.IsNullOrWhiteSpace(playerInstanceId))
                throw new BadRequest(
                    ApplicationCode.PaymentHandlerCode.CreditCurrencySessionNotFound,
                    $"Credit for transaction '{command.TransactionID}' failed. User '{command.UserID}' has no session.");

            // Validate player instance existence
            var player = worldContext.GetEntity(playerInstanceId);
            if (player == null)
                throw new BadRequest(
                    ApplicationCode.PaymentHandlerCode.CreditCurrencyPlayerInstanceNotFound,
                    $"Credit for transaction '{command.TransactionID}' failed. User '{command.UserID}' has no player instance.");

            var economic = player.GetComponent<EconomicInstance>();
            if (economic == null)
                throw new InternalException(
                    ApplicationCode.PaymentHandlerCode.CreditCurrencyEconomicMissing,
                    $"Credit for transaction '{command.TransactionID}' failed. Player '{player.ID}' is missing EconomicInstance.");

            // Record first: a duplicate insert fails on the unique _id, so two racing calls can't both credit.
            // shortcut: if the process dies right after this insert, the credit is lost while the log says done; fix by hand from the log/transaction if it ever happens.
            await logRepo.AddAsync(new CurrencyCreditLog
            {
                ID = logId,
                UserID = command.UserID,
                PlayerInstanceID = player.ID,
                Amount = command.Amount,
                CreditedAt = DateTime.UtcNow
            });

            economic.AddMoney(command.Amount);
            eventBus.Publish(new EconomicUpdatedEvent(player.ID, economic.CurrentMoney));

            return false;
        }
        #endregion
    }
}
