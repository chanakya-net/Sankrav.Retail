using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    internal Task<StatementWriteContext> CreateStatementWriteAsync(
        CancellationToken cancellationToken) =>
        StatementWriteContext.CreateAsync(
            this,
            new DbContextOptionsBuilder<StatementWriteContext>().UseNpgsql(Database.GetDbConnection()).Options,
            cancellationToken);
}
