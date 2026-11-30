using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPreferencesFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "methodology",
                table: "user_settings",
                type: "varchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "agile");

            migrationBuilder.AddColumn<string>(
                name: "summary_frequency",
                table: "user_settings",
                type: "varchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "weekly");

            migrationBuilder.AddColumn<int>(
                name: "user_id",
                table: "user_settings",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "i_x_user_settings_user_id",
                table: "user_settings",
                column: "user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "i_x_user_settings_user_id",
                table: "user_settings");

            migrationBuilder.DropColumn(
                name: "methodology",
                table: "user_settings");

            migrationBuilder.DropColumn(
                name: "summary_frequency",
                table: "user_settings");

            migrationBuilder.DropColumn(
                name: "user_id",
                table: "user_settings");
        }
    }
}
