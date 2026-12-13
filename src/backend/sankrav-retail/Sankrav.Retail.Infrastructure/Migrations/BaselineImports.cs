// Keep the original baseline and embedded SQL intact. Its designer imports the former
// namespace and resolves the current context through this alias.
global using ApplicationDbContext = Sankrav.Retail.Infrastructure.Data.ApplicationDbContext;

namespace Intelibill.Infrastructure.Data;
