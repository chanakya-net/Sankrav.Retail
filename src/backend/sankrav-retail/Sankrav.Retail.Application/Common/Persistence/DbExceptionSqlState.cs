using System.Data.Common;

namespace Sankrav.Retail.Application.Common.Persistence;

/// <summary>
/// The SQLSTATE of the first provider exception in an exception's inner chain, so a transaction runner
/// can map lock timeouts, deadlocks and serialization failures to its own retry or busy answer.
/// </summary>
internal static class DbExceptionSqlState
{
    public static string? Of(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException { SqlState: { } sqlState })
            {
                return sqlState;
            }
        }

        return null;
    }
}
