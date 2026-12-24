using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

/// <summary>
/// Streams an ordered query one page at a time. A page's query has finished, and its connection is back in the
/// pool, before the caller sees the page's first row. Response streams need this: each batch they send takes a
/// second connection for its access check, so holding one for the whole stream can exhaust the pool.
/// </summary>
/// <remarks>
/// Each page is its own snapshot. A row whose sort key changes between pages can be missed or repeated.
/// </remarks>
internal static class KeysetPages
{
    internal const int PageSize = 500;

    /// <param name="ordered">All rows, in a total order: end the sort with a unique column.</param>
    /// <param name="after">Matches the rows that follow the given row in that order.</param>
    /// <param name="cancellationToken">Stops the stream between and during pages.</param>
    internal static async IAsyncEnumerable<T> StreamAsync<T>(
        IOrderedQueryable<T> ordered,
        Func<T, Expression<Func<T, bool>>> after,
        [EnumeratorCancellation] CancellationToken cancellationToken)
        where T : class
    {
        T? last = null;
        while (true)
        {
            var page = await (last is null ? ordered : ordered.Where(after(last))).Take(PageSize).ToListAsync(cancellationToken);
            foreach (var row in page)
            {
                yield return row;
            }

            if (page.Count < PageSize)
            {
                yield break;
            }

            last = page[^1];
        }
    }
}
