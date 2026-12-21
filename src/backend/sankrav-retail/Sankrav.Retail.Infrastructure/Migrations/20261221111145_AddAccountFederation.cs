using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261221111145_AddAccountFederation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "centrally_blocked",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<long>(
            name: "minimum_revision",
            table: "users",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<int>(
            name: "attempts",
            table: "shop_invitations",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Guid>(
            name: "challenge_id",
            table: "shop_invitations",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "delivery_state",
            table: "shop_invitations",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "masked_email",
            table: "shop_invitations",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "next_attempt",
            table: "shop_invitations",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "version",
            table: "shop_invitations",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<Guid>(
            name: "account_link_id",
            table: "auth_sessions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "channel",
            table: "auth_sessions",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<Guid>(
            name: "installation_id",
            table: "auth_sessions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "provider_expires_at",
            table: "auth_sessions",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.AddColumn<long>(
            name: "provider_revision",
            table: "auth_sessions",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<string>(
            name: "provider_sid",
            table: "auth_sessions",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "status_verified_at",
            table: "auth_sessions",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.AddColumn<bool>(
            name: "strong_proof",
            table: "auth_sessions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "account_links",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                issuer = table.Column<string>(type: "text", nullable: false),
                subject = table.Column<string>(type: "text", nullable: false),
                linked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                link_acknowledged_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                protection_acknowledged_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                retired = table.Column<bool>(type: "boolean", nullable: false),
                profile_version = table.Column<long>(type: "bigint", nullable: false),
                contact_version = table.Column<long>(type: "bigint", nullable: false),
                projected_at = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_account_links", x => x.id);
                table.ForeignKey(
                    name: "fk_account_links_users_user_id",
                    column: x => x.user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "account_streams",
            columns: table => new
            {
                issuer = table.Column<string>(type: "text", nullable: false),
                position = table.Column<long>(type: "bigint", nullable: false),
                uncertain = table.Column<bool>(type: "boolean", nullable: false),
                quarantined = table.Column<bool>(type: "boolean", nullable: false),
                revoked_through = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_account_streams", x => x.issuer);
            });

        migrationBuilder.CreateIndex(
            name: "ix_shop_invitations_next_attempt",
            table: "shop_invitations",
            column: "next_attempt",
            filter: "next_attempt IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_auth_sessions_account_link_id",
            table: "auth_sessions",
            column: "account_link_id");

        migrationBuilder.CreateIndex(
            name: "ix_auth_sessions_provider_sid",
            table: "auth_sessions",
            column: "provider_sid",
            filter: "revoked_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_account_links_issuer_subject",
            table: "account_links",
            columns: new[] { "issuer", "subject" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_account_links_user_id",
            table: "account_links",
            column: "user_id",
            unique: true,
            filter: "NOT retired");

        migrationBuilder.AddForeignKey(
            name: "fk_auth_sessions_account_links_account_link_id",
            table: "auth_sessions",
            column: "account_link_id",
            principalTable: "account_links",
            principalColumn: "id");
        migrationBuilder.Sql("""
            CREATE TABLE account_attempts (
              handle text PRIMARY KEY, payload text, expires timestamptz NOT NULL, phase smallint NOT NULL DEFAULT 0);
            CREATE INDEX ON account_attempts(expires);
            CREATE TABLE account_app_attempts (
              handle text PRIMARY KEY, challenge text NOT NULL, channel text NOT NULL, installation uuid NOT NULL,
              shared_device boolean NOT NULL DEFAULT false, require_mfa boolean NOT NULL DEFAULT false,
              fresh boolean NOT NULL, expires timestamptz NOT NULL, bound timestamptz, payload text,
              code text UNIQUE, staged_until timestamptz, consumed timestamptz);
            CREATE INDEX ON account_app_attempts(expires);
            CREATE TABLE account_bindings (
              issuer text NOT NULL, sid text NOT NULL, subject text NOT NULL, PRIMARY KEY(issuer,sid));
            CREATE TABLE account_event_inbox (
              issuer text NOT NULL, event_id text NOT NULL, position bigint NOT NULL, digest text NOT NULL,
              payload text NOT NULL, received timestamptz NOT NULL, applied timestamptz,
              PRIMARY KEY(issuer,event_id), UNIQUE(issuer,position));
            CREATE TABLE account_logout_inbox (
              issuer text NOT NULL, notice text NOT NULL, digest text NOT NULL, received timestamptz NOT NULL,
              PRIMARY KEY(issuer,notice));
            CREATE TABLE account_tombstones (
              issuer text NOT NULL, subject text NOT NULL, sid text NOT NULL, retain_until timestamptz NOT NULL,
              PRIMARY KEY(issuer,subject,sid));
            CREATE TABLE account_signals (
              link_id uuid REFERENCES account_links NOT NULL, kind text NOT NULL, id uuid UNIQUE NOT NULL,
              attempts int NOT NULL DEFAULT 0, due timestamptz, retry_after timestamptz, failed boolean NOT NULL DEFAULT false,
              PRIMARY KEY(link_id,kind));
            CREATE INDEX ON account_signals(due) WHERE due IS NOT NULL;
            CREATE TABLE account_terminations (
              issuer text NOT NULL, subject text NOT NULL, sid text NOT NULL, attempts int NOT NULL DEFAULT 0,
              due timestamptz, failed boolean NOT NULL DEFAULT false, finished_at timestamptz, PRIMARY KEY(issuer,subject,sid));
            CREATE INDEX ON account_terminations(due) WHERE due IS NOT NULL;
            CREATE TABLE account_reviews (issuer text NOT NULL, subject text NOT NULL, case_id text NOT NULL,
              created timestamptz NOT NULL, due timestamptz NOT NULL DEFAULT now(), status text, revision bigint NOT NULL DEFAULT 0, sent bigint NOT NULL DEFAULT 0,
              PRIMARY KEY(issuer,case_id));
            CREATE TABLE account_join_audit (invitation_id uuid PRIMARY KEY, link_id uuid REFERENCES account_links NOT NULL,
              accepted timestamptz NOT NULL);
            CREATE TABLE account_lease (id int PRIMARY KEY, holder uuid NOT NULL, expires timestamptz NOT NULL);
            CREATE TABLE account_collisions (issuer text, subject text, observed_at timestamptz NOT NULL, PRIMARY KEY(issuer,subject));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TABLE account_attempts, account_app_attempts, account_bindings, account_event_inbox, account_logout_inbox, account_tombstones, account_signals, account_terminations, account_reviews, account_join_audit, account_lease, account_collisions;");
        migrationBuilder.DropForeignKey(
            name: "fk_auth_sessions_account_links_account_link_id",
            table: "auth_sessions");

        migrationBuilder.DropTable(
            name: "account_links");

        migrationBuilder.DropTable(
            name: "account_streams");

        migrationBuilder.DropIndex(
            name: "ix_shop_invitations_next_attempt",
            table: "shop_invitations");

        migrationBuilder.DropIndex(
            name: "ix_auth_sessions_account_link_id",
            table: "auth_sessions");

        migrationBuilder.DropIndex(
            name: "ix_auth_sessions_provider_sid",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "centrally_blocked",
            table: "users");

        migrationBuilder.DropColumn(
            name: "minimum_revision",
            table: "users");

        migrationBuilder.DropColumn(
            name: "attempts",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "challenge_id",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "delivery_state",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "masked_email",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "next_attempt",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "version",
            table: "shop_invitations");

        migrationBuilder.DropColumn(
            name: "account_link_id",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "channel",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "installation_id",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "provider_expires_at",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "provider_revision",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "provider_sid",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "status_verified_at",
            table: "auth_sessions");

        migrationBuilder.DropColumn(
            name: "strong_proof",
            table: "auth_sessions");
    }
}
