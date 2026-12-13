// Keep the original baseline and embedded SQL intact. Its designer imports the former
// namespace and resolves the current context through this alias.
global using LicensingDbContext = Sankrav.Retail.Admin.Infrastructure.Data.LicensingDbContext;

namespace Intelibill.Licensing.Infrastructure.Data;
