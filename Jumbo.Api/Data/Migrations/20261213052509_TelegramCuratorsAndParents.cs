using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Jumbo.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class TelegramCuratorsAndParents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "curator_telegram_id",
                table: "school_classes",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "telegram_followers",
                columns: table => new
                {
                    telegram_follower_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    chat_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    phone = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: true),
                    telegram_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    lang = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    last_exam_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_award_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    notify_off = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_telegram_followers", x => x.telegram_follower_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_school_classes_curator_telegram_id",
                table: "school_classes",
                column: "curator_telegram_id");

            migrationBuilder.CreateIndex(
                name: "ix_telegram_followers_chat_id_kind",
                table: "telegram_followers",
                columns: new[] { "chat_id", "kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_telegram_followers_phone",
                table: "telegram_followers",
                column: "phone");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "telegram_followers");

            migrationBuilder.DropIndex(
                name: "ix_school_classes_curator_telegram_id",
                table: "school_classes");

            migrationBuilder.DropColumn(
                name: "curator_telegram_id",
                table: "school_classes");
        }
    }
}
