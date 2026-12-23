# Common owns the server, database, firewall, administration and server settings.
locals {
  database_server = "psql-sankrav-common-dev"
  database_host   = "${local.database_server}.postgres.database.azure.com"
}
