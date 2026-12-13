using System.Linq.Expressions;
using Sankrav.Retail.Shared.Web.Persistence;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    internal IQueryable<TResult> SelectScalar<TResult>(
        Expression<Func<TResult>> value) => FromExpression(SingleValueQuery
        .Select(value));
}
