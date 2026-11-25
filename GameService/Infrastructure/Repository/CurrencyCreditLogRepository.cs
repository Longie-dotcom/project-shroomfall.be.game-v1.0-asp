using Application.Interface.Repository;
using Domain.Snapshot.PaymentDomain;
using Infrastructure.Persistence;
using Infrastructure.Repository.Base;

namespace Infrastructure.Repository
{
    public class CurrencyCreditLogRepository : GenericRepository<CurrencyCreditLog>, ICurrencyCreditLogRepository
    {
        #region Attributes
        #endregion

        #region Properties
        #endregion

        public CurrencyCreditLogRepository(
            GameDBContext context) : base(context) { }

        #region Methods
        #endregion
    }
}
