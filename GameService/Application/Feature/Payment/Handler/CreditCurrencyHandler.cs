using Application.Feature.Abstraction;
using Application.Feature.Payment.Command;
using Application.Interface.Realtime.Events;
using Application.Interface.Realtime.Events.Game;
using Application.Interface.Realtime.Managers;
using Application.Interface.Repository;
using Application.Interface.Repository.Base;
using Application.Service.WorldService;
using Application.Service.WorldService.Persistence;
using Domain.DomainException;
using Domain.Runtime.EntityDomain;
using Domain.Runtime.EntityDomain.Component;
using Domain.Snapshot.PaymentDomain;
using Microsoft.Extensions.Logging;
using ResponseCode;

namespace Application.Feature.Payment.Handler
{
    public class CreditCurrencyHandler : IHandler<CreditCurrencyCommand, bool>
    {
        #region Attributes
        private readonly IUnitOfWork nonRelational;
        private readonly WorldContext worldContext;
        private readonly ISessionManager sessionManager;
        private readonly IEventBus eventBus;
        private readonly EntityPersistence entityPersistence;
        private readonly ILogger<CreditCurrencyHandler> logger;
        #endregion

        #region Properties
        #endregion

        public CreditCurrencyHandler(
            IUnitOfWork nonRelational,
            WorldContext worldContext,
            ISessionManager sessionManager,
            IEventBus eventBus,
            EntityPersistence entityPersistence,
            ILogger<CreditCurrencyHandler> logger)
        {
            this.nonRelational = nonRelational;
            this.worldContext = worldContext;
            this.sessionManager = sessionManager;
            this.eventBus = eventBus;
            this.entityPersistence = entityPersistence;
            this.logger = logger;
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
            // Transaction IDs are management auto-increment numbers that restart when its database is reset,
            // so the user is part of the key: a reused number on another account must not count as a duplicate
            var logId = $"{command.UserID}_{command.TransactionID}";
            var existingLog = await logRepo.GetByIdAsync(logId);
            if (existingLog != null)
            {
                logger.LogWarning(
                    "Credit skipped: transaction {TransactionId} was already credited {Amount} to player {PlayerInstanceId} at {CreditedAt}. No money added now.",
                    command.TransactionID, existingLog.Amount, existingLog.PlayerInstanceID, existingLog.CreditedAt);
                return true;
            }

            // Validate session existence (the money goes to the character in session)
            var playerInstanceId = sessionManager.Get(command.UserID);
            logger.LogInformation(
                "Credit request: transaction {TransactionId}, user {UserId}, amount {Amount}, session player {PlayerInstanceId}.",
                command.TransactionID, command.UserID, command.Amount, playerInstanceId ?? "<none>");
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
            await logRepo.AddAsync(new CurrencyCreditLog
            {
                ID = logId,
                UserID = command.UserID,
                PlayerInstanceID = player.ID,
                Amount = command.Amount,
                CreditedAt = DateTime.UtcNow
            });

            int moneyBefore = economic.CurrentMoney;
            economic.AddMoney(command.Amount);

            // The player is otherwise saved only on quit; save now so a restart can't lose money whose log is already written
            await entityPersistence.SaveManyAsync(new List<EntityInstance> { player });

            logger.LogInformation(
                "Credit applied: transaction {TransactionId}, player {PlayerInstanceId} money {MoneyBefore} -> {MoneyAfter} (+{Amount}), saved to database.",
                command.TransactionID, player.ID, moneyBefore, economic.CurrentMoney, command.Amount);

            eventBus.Publish(new EconomicUpdatedEvent(player.ID, economic.CurrentMoney));

            return false;
        }
        #endregion
    }
}
