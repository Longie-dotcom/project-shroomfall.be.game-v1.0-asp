namespace Application.Feature.Payment.Command
{
    public class CreditCurrencyCommand
    {
        #region Attributes
        #endregion

        #region Properties
        public long TransactionID { get; }
        public string UserID { get; }
        public int Amount { get; }
        #endregion

        public CreditCurrencyCommand(
            long transactionId,
            string userId,
            int amount)
        {
            TransactionID = transactionId;
            UserID = userId;
            Amount = amount;
        }

        #region Methods
        #endregion
    }
}
