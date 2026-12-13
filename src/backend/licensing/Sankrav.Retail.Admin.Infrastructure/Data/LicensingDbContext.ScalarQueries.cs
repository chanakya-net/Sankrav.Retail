using System.Linq.Expressions;
using Sankrav.Retail.Shared.Web.Persistence;

namespace Sankrav.Retail.Admin.Infrastructure.Data;

public sealed partial class LicensingDbContext
{

    internal IQueryable<TResult> SelectScalar<TResult>(
        Expression<Func<TResult>> value) => FromExpression(SingleValueQuery
        .Select(value));
}
