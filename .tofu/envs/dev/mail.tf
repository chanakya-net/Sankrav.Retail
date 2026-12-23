locals {
  smtp_secret_names = {
    host_secret_name       = "dotplus-smtp-host"
    username_secret_name   = "dotplus-smtp-username"
    password_secret_name   = "dotplus-smtp-password"
    from_email_secret_name = "dotplus-smtp-from-email"
  }

  merchant_mail_delivery = merge(local.smtp_secret_names, {
    enabled                = var.enable_mail_delivery
    from_name              = "Sankrav Retail Dev"
    outbox_key_secret_name = var.enable_mail_delivery ? "identity-mail-aes-key" : null
  })
}
