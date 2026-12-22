using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VereinMember.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberProfileVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BirthDateVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "CityVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "CountryVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "EmailVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "FirstNameVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "LastNameVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "NotesVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "PhoneVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "StreetVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");

            migrationBuilder.AddColumn<string>(
                name: "ZipCodeVisibility",
                schema: "Membership",
                table: "Member",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "OnlyMe");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BirthDateVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "CityVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "CountryVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "EmailVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "FirstNameVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "LastNameVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "NotesVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "PhoneVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "StreetVisibility",
                schema: "Membership",
                table: "Member");

            migrationBuilder.DropColumn(
                name: "ZipCodeVisibility",
                schema: "Membership",
                table: "Member");
        }
    }
}
