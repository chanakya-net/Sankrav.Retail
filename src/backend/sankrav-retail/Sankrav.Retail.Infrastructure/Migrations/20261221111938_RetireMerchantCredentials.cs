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
    }
}
