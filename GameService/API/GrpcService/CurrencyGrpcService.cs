using Application.Feature.Abstraction;
using Application.Feature.Payment.Command;
using Contract.Grpc.Currency;
using Grpc.Core;

namespace API.GrpcService
{
    public class CurrencyGrpcService : CurrencyService.CurrencyServiceBase
    {
        #region Attributes
        private readonly IDispatcher dispatcher;
        #endregion

        #region Properties
        #endregion

        public CurrencyGrpcService(
            IDispatcher dispatcher)
        {
            this.dispatcher = dispatcher;
        }

        #region Methods
        public override async Task<CreditCurrencyResponse> CreditCurrency(
            CreditCurrencyRequest request,
            ServerCallContext context)
        {
            var alreadyCredited = await dispatcher.Send<CreditCurrencyCommand, bool>(
                new CreditCurrencyCommand(request.TransactionId, request.UserId, request.Amount));

            return new CreditCurrencyResponse
            {
                AlreadyCredited = alreadyCredited
            };
        }
        #endregion
    }
}
