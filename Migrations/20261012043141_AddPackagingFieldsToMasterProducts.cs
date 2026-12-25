using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroCartAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddPackagingFieldsToMasterProducts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BackImageUrl",
                table: "MasterProducts",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BatchNumber",
                table: "MasterProducts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ConfidenceScore",
                table: "MasterProducts",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "ExpiryDate",
                table: "MasterProducts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HsnCode",
                table: "MasterProducts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageLicense",
                table: "MasterProducts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageSource",
                table: "MasterProducts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Ingredients",
                table: "MasterProducts",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastVerifiedAt",
                table: "MasterProducts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Manufacturer",
                table: "MasterProducts",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MfgDate",
                table: "MasterProducts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProvenanceJson",
                table: "MasterProducts",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationStatus",
                table: "MasterProducts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BackImageUrl",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "BatchNumber",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "ConfidenceScore",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "HsnCode",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "ImageLicense",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "ImageSource",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "Ingredients",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "LastVerifiedAt",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "Manufacturer",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "MfgDate",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "ProvenanceJson",
                table: "MasterProducts");

            migrationBuilder.DropColumn(
                name: "VerificationStatus",
                table: "MasterProducts");
        }
    }
}
