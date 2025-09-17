using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroCartAPI.Migrations
{
    /// <inheritdoc />
    public partial class updateTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_userAddresses_UserAddressId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_userAddresses_DeliveryPointAddresses_DeliveryPointId",
                table: "userAddresses");

            migrationBuilder.DropPrimaryKey(
                name: "PK_userAddresses",
                table: "userAddresses");

            migrationBuilder.RenameTable(
                name: "userAddresses",
                newName: "UserAddresses");

            migrationBuilder.RenameIndex(
                name: "IX_userAddresses_DeliveryPointId",
                table: "UserAddresses",
                newName: "IX_UserAddresses_DeliveryPointId");

            migrationBuilder.AddColumn<string>(
                name: "AdditionalInfo",
                table: "UserAddresses",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserAddresses",
                table: "UserAddresses",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_UserAddresses_UserAddressId",
                table: "Orders",
                column: "UserAddressId",
                principalTable: "UserAddresses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_UserAddresses_DeliveryPointAddresses_DeliveryPointId",
                table: "UserAddresses",
                column: "DeliveryPointId",
                principalTable: "DeliveryPointAddresses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_UserAddresses_UserAddressId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_UserAddresses_DeliveryPointAddresses_DeliveryPointId",
                table: "UserAddresses");

            migrationBuilder.DropPrimaryKey(
                name: "PK_UserAddresses",
                table: "UserAddresses");

            migrationBuilder.DropColumn(
                name: "AdditionalInfo",
                table: "UserAddresses");

            migrationBuilder.RenameTable(
                name: "UserAddresses",
                newName: "userAddresses");

            migrationBuilder.RenameIndex(
                name: "IX_UserAddresses_DeliveryPointId",
                table: "userAddresses",
                newName: "IX_userAddresses_DeliveryPointId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_userAddresses",
                table: "userAddresses",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_userAddresses_UserAddressId",
                table: "Orders",
                column: "UserAddressId",
                principalTable: "userAddresses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_userAddresses_DeliveryPointAddresses_DeliveryPointId",
                table: "userAddresses",
                column: "DeliveryPointId",
                principalTable: "DeliveryPointAddresses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
