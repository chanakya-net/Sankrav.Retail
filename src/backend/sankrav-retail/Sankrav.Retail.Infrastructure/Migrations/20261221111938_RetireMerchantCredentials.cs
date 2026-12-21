using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261221111938_RetireMerchantCredentials : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            LOCK TABLE users IN ACCESS EXCLUSIVE MODE;
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM users) THEN
                    RAISE EXCEPTION 'Retail Account cutover requires an empty users table. Provision a new merchant database.';
                END IF;
            END $$;
            """);

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.coverage_transfer_shop_inspect(p_account uuid, p_shop uuid, p_affiliation uuid, p_transfer uuid, p_event uuid, p_actor uuid, p_membership uuid, p_version bigint, p_revision bigint, p_digest text, p_at timestamp with time zone) RETURNS TABLE(reason text, permit_count integer, max_permit_valid_until timestamp with time zone, permit_digest text)
                LANGUAGE sql STABLE SECURITY DEFINER
                SET search_path TO 'pg_catalog'
                AS $$
                WITH gate AS (
                    SELECT p_account = nullif(current_setting('app.entitlement_account_id', true), '')::uuid
                        AND p_shop = nullif(current_setting('app.active_shop_id', true), '')::uuid
                        AND EXISTS (SELECT FROM public.entitlement_request_uses u
                            WHERE u.replay_id = nullif(current_setting('app.entitlement_replay_id', true), '')::uuid
                                AND u.xmin = pg_current_xact_id()::xid) AS ok
                ), consent AS (
                    SELECT e.generation FROM public.coverage_transfer_consent_events e
                    WHERE e.id = p_event AND e.transfer_id = p_transfer AND e.kind = 'Accepted' AND e.shop_id = p_shop
                        AND e.account_id = p_account AND e.affiliation_request_id = p_affiliation
                        AND e.proposal_revision = p_revision AND e.terms_digest = p_digest AND e.actor_id = p_actor
                        AND e.membership_id = p_membership AND e.authority_version = p_version
                ), permits AS (
                    -- Match the licensing digest without changing the bytes bound to existing proposal terms.
                    SELECT count(*)::int AS cnt, max(p.valid_until) AS max_end,
                        encode(sha256(convert_to(coalesce(string_agg(p.id::text || '/' || extract(epoch FROM p.not_before)::text
                            || '/' || extract(epoch FROM p.valid_until)::text, ',' ORDER BY p.id), ''), 'UTF8')), 'hex') AS digest
                    FROM public.offline_license_permits p WHERE p.shop_id = p_shop AND p.valid_until > p_at
                )
                SELECT CASE
                    WHEN NOT EXISTS (SELECT FROM consent) THEN 'ShopConsentMissing'
                    WHEN EXISTS (SELECT FROM public.coverage_transfer_consent_events v, consent c
                        WHERE v.transfer_id = p_transfer
                            AND (v.generation > c.generation OR (v.generation = c.generation AND v.kind = 'Revoked')))
                        THEN 'ShopConsentSuperseded'
                    WHEN NOT EXISTS (SELECT FROM public.shop_memberships m JOIN public.users u ON u.id = m.user_id
                        WHERE u.is_login_enabled AND NOT u.centrally_blocked AND u.email IS NOT NULL AND u.is_email_verified
                        AND m.id = p_membership AND m.shop_id = p_shop
                        AND m.user_id = p_actor AND m.role = 'Owner' AND m.status = 'Active' AND m.authority_version = p_version)
                        THEN 'ShopOwnerChanged'
                    WHEN NOT EXISTS (SELECT FROM public.shop_license_states s WHERE s.shop_id = p_shop
                        AND s.account_id = p_account AND s.affiliation_request_id = p_affiliation AND s.state <> 'Closed')
                        THEN 'AffiliationChanged'
                END, pm.cnt, pm.max_end, pm.digest
                FROM gate g CROSS JOIN permits pm WHERE g.ok
            $$;
            """);

        migrationBuilder.DropForeignKey(
            name: "fk_shop_invitations_users_pending_user_id",
            table: "shop_invitations");

        migrationBuilder.DropTable(
            name: "email_ownership_challenges");

        migrationBuilder.DropTable(
            name: "identity_mail");

        migrationBuilder.DropTable(
            name: "identity_sms");

        migrationBuilder.DropTable(
            name: "password_reset_tokens");

        migrationBuilder.DropTable(
            name: "phone_challenges");

        migrationBuilder.DropIndex(
            name: "ix_users_account_deletion_requested_at",
            table: "users");

        migrationBuilder.DropIndex(
            name: "ix_users_pending_invitation_email",
            table: "users");

        migrationBuilder.DropCheckConstraint(
            name: "ck_users_pending_invitation_state",
            table: "users");

        migrationBuilder.DropIndex(
            name: "ix_shop_invitations_pending_user_id",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "account_deletion_requested_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "is_phone_verified",
            table: "users");

        migrationBuilder.DropColumn(
            name: "password_hash",
            table: "users");

        migrationBuilder.DropColumn(
            name: "pending_invitation_email",
            table: "users");

        migrationBuilder.DropColumn(
            name: "phone_verified_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "pending_user_id",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "token_hash",
            table: "shop_invitations");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "account_deletion_requested_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "is_phone_verified",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "password_hash",
            table: "users",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "pending_invitation_email",
            table: "users",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "phone_verified_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "pending_user_id",
            table: "shop_invitations",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "token_hash",
            table: "shop_invitations",
            type: "character varying(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "email_ownership_challenges",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                destination = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                purpose = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                security_version = table.Column<long>(type: "bigint", nullable: false),
                token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_email_ownership_challenges", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "identity_mail",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                challenge_id = table.Column<Guid>(type: "uuid", nullable: true),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                destination = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                encrypted_content = table.Column<string>(type: "text", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                invitation_id = table.Column<Guid>(type: "uuid", nullable: true),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                password_reset_token_id = table.Column<Guid>(type: "uuid", nullable: true),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_mail", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "identity_sms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                challenge_id = table.Column<Guid>(type: "uuid", nullable: true),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                destination = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                encrypted_content = table.Column<string>(type: "text", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_sms", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "password_reset_tokens",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                destination = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                is_used = table.Column<bool>(type: "boolean", nullable: false),
                security_version = table.Column<long>(type: "bigint", nullable: false),
                token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_password_reset_tokens", x => x.id);
                table.ForeignKey(
                    name: "fk_password_reset_tokens_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "phone_challenges",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                code_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                destination = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                key_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                purpose = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                resend_allowed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                security_version = table.Column<long>(type: "bigint", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_phone_challenges", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_users_account_deletion_requested_at",
            table: "users",
            column: "account_deletion_requested_at",
            filter: "account_deletion_requested_at IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_users_pending_invitation_email",
            table: "users",
            column: "pending_invitation_email",
            unique: true,
            filter: "pending_invitation_email IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_users_pending_invitation_state",
            table: "users",
            sql: "pending_invitation_email IS NULL OR (email IS NULL AND is_email_verified = FALSE AND phone_number IS NULL AND is_phone_verified = FALSE AND password_hash IS NULL AND is_login_enabled = FALSE AND requires_operator_recovery = FALSE)");

        migrationBuilder.CreateIndex(
            name: "ix_shop_invitations_pending_user_id",
            table: "shop_invitations",
            column: "pending_user_id",
            filter: "pending_user_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_email_ownership_challenges_destination_created_at",
            table: "email_ownership_challenges",
            columns: new[] { "destination", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_email_ownership_challenges_user_id_purpose",
            table: "email_ownership_challenges",
            columns: new[] { "user_id", "purpose" });

        migrationBuilder.CreateIndex(
            name: "ix_identity_mail_completed_at_next_attempt_at",
            table: "identity_mail",
            columns: new[] { "completed_at", "next_attempt_at" });

        migrationBuilder.CreateIndex(
            name: "ix_identity_mail_destination_created_at",
            table: "identity_mail",
            columns: new[] { "destination", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_identity_mail_invitation_id",
            table: "identity_mail",
            column: "invitation_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_mail_password_reset_token_id",
            table: "identity_mail",
            column: "password_reset_token_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_sms_challenge_id",
            table: "identity_sms",
            column: "challenge_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_sms_completed_at_next_attempt_at",
            table: "identity_sms",
            columns: new[] { "completed_at", "next_attempt_at" });

        migrationBuilder.CreateIndex(
            name: "ix_identity_sms_destination_created_at",
            table: "identity_sms",
            columns: new[] { "destination", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_password_reset_tokens_user_id",
            table: "password_reset_tokens",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_phone_challenges_destination_created_at",
            table: "phone_challenges",
            columns: new[] { "destination", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_phone_challenges_user_id_purpose",
            table: "phone_challenges",
            columns: new[] { "user_id", "purpose" });

        migrationBuilder.AddForeignKey(
            name: "fk_shop_invitations_users_pending_user_id",
            table: "shop_invitations",
            column: "pending_user_id",
            principalTable: "users",
            principalColumn: "id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.coverage_transfer_shop_inspect(p_account uuid, p_shop uuid, p_affiliation uuid, p_transfer uuid, p_event uuid, p_actor uuid, p_membership uuid, p_version bigint, p_revision bigint, p_digest text, p_at timestamp with time zone) RETURNS TABLE(reason text, permit_count integer, max_permit_valid_until timestamp with time zone, permit_digest text)
                LANGUAGE sql STABLE SECURITY DEFINER
                SET search_path TO 'pg_catalog'
                AS $$
                WITH gate AS (
                    SELECT p_account = nullif(current_setting('app.entitlement_account_id', true), '')::uuid
                        AND p_shop = nullif(current_setting('app.active_shop_id', true), '')::uuid
                        AND EXISTS (SELECT FROM public.entitlement_request_uses u
                            WHERE u.replay_id = nullif(current_setting('app.entitlement_replay_id', true), '')::uuid
                                AND u.xmin = pg_current_xact_id()::xid) AS ok
                ), consent AS (
                    SELECT e.generation FROM public.coverage_transfer_consent_events e
                    WHERE e.id = p_event AND e.transfer_id = p_transfer AND e.kind = 'Accepted' AND e.shop_id = p_shop
                        AND e.account_id = p_account AND e.affiliation_request_id = p_affiliation
                        AND e.proposal_revision = p_revision AND e.terms_digest = p_digest AND e.actor_id = p_actor
                        AND e.membership_id = p_membership AND e.authority_version = p_version
                ), permits AS (
                    -- Match the licensing digest without changing the bytes bound to existing proposal terms.
                    SELECT count(*)::int AS cnt, max(p.valid_until) AS max_end,
                        encode(sha256(convert_to(coalesce(string_agg(p.id::text || '/' || extract(epoch FROM p.not_before)::text
                            || '/' || extract(epoch FROM p.valid_until)::text, ',' ORDER BY p.id), ''), 'UTF8')), 'hex') AS digest
                    FROM public.offline_license_permits p WHERE p.shop_id = p_shop AND p.valid_until > p_at
                )
                SELECT CASE
                    WHEN NOT EXISTS (SELECT FROM consent) THEN 'ShopConsentMissing'
                    WHEN EXISTS (SELECT FROM public.coverage_transfer_consent_events v, consent c
                        WHERE v.transfer_id = p_transfer
                            AND (v.generation > c.generation OR (v.generation = c.generation AND v.kind = 'Revoked')))
                        THEN 'ShopConsentSuperseded'
                    WHEN NOT EXISTS (SELECT FROM public.shop_memberships m JOIN public.users u ON u.id = m.user_id
                        WHERE u.is_login_enabled AND ((u.email IS NOT NULL AND u.is_email_verified)
                            OR (u.phone_number IS NOT NULL AND u.is_phone_verified))
                        AND m.id = p_membership AND m.shop_id = p_shop
                        AND m.user_id = p_actor AND m.role = 'Owner' AND m.status = 'Active' AND m.authority_version = p_version)
                        THEN 'ShopOwnerChanged'
                    WHEN NOT EXISTS (SELECT FROM public.shop_license_states s WHERE s.shop_id = p_shop
                        AND s.account_id = p_account AND s.affiliation_request_id = p_affiliation AND s.state <> 'Closed')
                        THEN 'AffiliationChanged'
                END, pm.cnt, pm.max_end, pm.digest
                FROM gate g CROSS JOIN permits pm WHERE g.ok
            $$;
            """);
    }
}
