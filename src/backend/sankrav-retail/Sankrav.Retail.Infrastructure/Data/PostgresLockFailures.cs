using Npgsql;

namespace Sankrav.Retail.Infrastructure.Data;

internal static class PostgresLockFailures
{
    /// <summary>
    /// True when PostgreSQL refused a lock within <c>lock_timeout</c> (55P03), thrown directly or wrapped once,
    /// as the execution strategy hands back a lock timeout it counts as transient.
    /// </summary>
    public static bool IsLockTimeout(Exception exception) =>
        (exception as PostgresException ?? exception.InnerException as PostgresException)?.SqlState
        == PostgresErrorCodes.LockNotAvailable;
}
