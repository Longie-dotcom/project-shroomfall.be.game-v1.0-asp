using Domain.Abstraction;
using MongoDB.Bson.Serialization.Attributes;

namespace Domain.Snapshot.PaymentDomain
{
    /// <summary>
    /// One row per management-service transaction already credited, so repeated gRPC calls never credit twice.
    /// </summary>
    public class CurrencyCreditLog : ISnapshot
    {
        [BsonId]
        public string ID { get; set; } = string.Empty; // UserTransaction.ID from the management service
        public string UserID { get; set; } = string.Empty;
        public string PlayerInstanceID { get; set; } = string.Empty;
        public int Amount { get; set; }
        public DateTime CreditedAt { get; set; }
    }
}
