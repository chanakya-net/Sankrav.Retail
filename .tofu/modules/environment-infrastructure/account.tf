variable "account" {
  description = "Publisher workload and edge settings for hosted Account sign-in"
  type = object({
    issuer          = string
    publisher       = string
    workload        = string
    public_origin   = string
    receiver_origin = string
    proxy_cidrs     = list(string)
    key_mount       = string
    mobile_links = optional(object({
      android_package     = string
      android_cert_sha256 = string
      apple_app_id        = string
    }))
  })
  default = null
}

locals {
  account_secrets = var.account == null ? {} : {
    account-cert = "retail-publisher-client-certificate"
    account-key  = "retail-publisher-client-private-key"
  }
  account_api = var.account == null ? tomap({}) : merge({
    Account__Issuer                        = var.account.issuer
    Account__Publisher                     = var.account.publisher
    Account__Workload                      = var.account.workload
    Account__PublicOrigin                  = var.account.public_origin
    Account__ReceiverOrigin                = var.account.receiver_origin
    Account__ReceiverPort                  = "8081"
    Account__ClientCertificate             = "/run/retail-identity/account-cert"
    Account__ClientPrivateKey              = "/run/retail-identity/account-key"
    Account__KeyDirectory                  = "/var/retail-keys"
    Account__Channels__android__ReturnLink = "${var.account.public_origin}/app-return/android"
    Account__Channels__ios__ReturnLink     = "${var.account.public_origin}/app-return/ios"
  }, { for i, network in var.account.proxy_cidrs : "Proxy__KnownNetworks__${i}" => network })

  account_web = var.account == null ? tomap({}) : merge({
    PUBLIC_ORIGIN   = var.account.public_origin
    RECEIVER_ORIGIN = var.account.receiver_origin
    RECEIVER_TARGET = "http://ca-retail-api-${var.env}:8081"
    TRUSTED_EDGE    = join(",", var.account.proxy_cidrs)
    }, var.account.mobile_links == null ? {} : {
    ANDROID_PACKAGE     = var.account.mobile_links.android_package
    ANDROID_CERT_SHA256 = var.account.mobile_links.android_cert_sha256
    APPLE_APP_ID        = var.account.mobile_links.apple_app_id
  })
}

# Azure can assign a different revision name during apply, including when the
# receiver patch itself runs. Trigger from desired inputs known to the plan.
output "api_configuration_fingerprint" {
  value = sha256(jsonencode({
    image       = coalesce(var.application_images.api, var.bootstrap_image)
    environment = local.api_environment
    secrets     = merge(local.hsn_secret_references, local.mail_secret_references, local.account_secrets)
    telemetry   = var.new_relic_api_key_secret_name
    key_mount   = try(var.account.key_mount, null)
    resources   = local.api_resources[var.env]
    identity    = var.app_identity.id
  }))
}
