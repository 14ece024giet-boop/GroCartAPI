using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroCartAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddConfigurableDistanceLocalityDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "UserAddresses",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "UserAddresses",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PinCode",
                table: "UserAddresses",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Sellers",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryRadiusKm",
                table: "Sellers",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "Sellers",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "Sellers",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PinCode",
                table: "Sellers",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RestrictToAllowedZones",
                table: "Sellers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryPinCode",
                table: "Orders",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DistanceKm",
                table: "Orders",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "DeliveryPointAddresses",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "DeliveryPointAddresses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "DeliveryPointAddresses",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "DeliveryPointAddresses",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PinCode",
                table: "DeliveryPointAddresses",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseDistanceKm",
                table: "DeliveryFeeConfigs",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "ChargeRoundUpPerKm",
                table: "DeliveryFeeConfigs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "FreeOverBaseDistanceOnly",
                table: "DeliveryFeeConfigs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxDeliveryRadiusKm",
                table: "DeliveryFeeConfigs",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinRiderPayout",
                table: "DeliveryFeeConfigs",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PerKmFeeAfterBase",
                table: "DeliveryFeeConfigs",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RoadWindingFactor",
                table: "DeliveryFeeConfigs",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "SellerDeliveryZones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SellerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveryPointId = table.Column<int>(type: "int", nullable: false),
                    AllowedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AllowedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellerDeliveryZones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SellerDeliveryZones_DeliveryPointAddresses_DeliveryPointId",
                        column: x => x.DeliveryPointId,
                        principalTable: "DeliveryPointAddresses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SellerDeliveryZones_Sellers_SellerId",
                        column: x => x.SellerId,
                        principalTable: "Sellers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SellerDeliveryZones_DeliveryPointId",
                table: "SellerDeliveryZones",
                column: "DeliveryPointId");

            migrationBuilder.CreateIndex(
                name: "IX_SellerDeliveryZones_SellerId_DeliveryPointId",
                table: "SellerDeliveryZones",
                columns: new[] { "SellerId", "DeliveryPointId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SellerDeliveryZones");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "UserAddresses");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "UserAddresses");

            migrationBuilder.DropColumn(
                name: "PinCode",
                table: "UserAddresses");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Sellers");

            migrationBuilder.DropColumn(
                name: "DeliveryRadiusKm",
                table: "Sellers");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Sellers");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Sellers");

            migrationBuilder.DropColumn(
                name: "PinCode",
                table: "Sellers");

            migrationBuilder.DropColumn(
                name: "RestrictToAllowedZones",
                table: "Sellers");

            migrationBuilder.DropColumn(
                name: "DeliveryPinCode",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DistanceKm",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "City",
                table: "DeliveryPointAddresses");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "DeliveryPointAddresses");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "DeliveryPointAddresses");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "DeliveryPointAddresses");

            migrationBuilder.DropColumn(
                name: "PinCode",
                table: "DeliveryPointAddresses");

            migrationBuilder.DropColumn(
                name: "BaseDistanceKm",
                table: "DeliveryFeeConfigs");

            migrationBuilder.DropColumn(
                name: "ChargeRoundUpPerKm",
                table: "DeliveryFeeConfigs");

            migrationBuilder.DropColumn(
                name: "FreeOverBaseDistanceOnly",
                table: "DeliveryFeeConfigs");

            migrationBuilder.DropColumn(
                name: "MaxDeliveryRadiusKm",
                table: "DeliveryFeeConfigs");

            migrationBuilder.DropColumn(
                name: "MinRiderPayout",
                table: "DeliveryFeeConfigs");

            migrationBuilder.DropColumn(
                name: "PerKmFeeAfterBase",
                table: "DeliveryFeeConfigs");

            migrationBuilder.DropColumn(
                name: "RoadWindingFactor",
                table: "DeliveryFeeConfigs");
        }
    }
}
