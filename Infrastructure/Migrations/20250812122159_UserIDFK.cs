using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UserIDFK : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UserOTPs_Users_Email",
                table: "UserOTPs");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Users_Email",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_UserOTPs_Email",
                table: "UserOTPs");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "UserOTPs");

            migrationBuilder.AddColumn<Guid>(
                name: "UserID",
                table: "UserOTPs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UserID",
                table: "UserOTPs");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "UserOTPs",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Users_Email",
                table: "Users",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_UserOTPs_Email",
                table: "UserOTPs",
                column: "Email");

            migrationBuilder.AddForeignKey(
                name: "FK_UserOTPs_Users_Email",
                table: "UserOTPs",
                column: "Email",
                principalTable: "Users",
                principalColumn: "Email",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
