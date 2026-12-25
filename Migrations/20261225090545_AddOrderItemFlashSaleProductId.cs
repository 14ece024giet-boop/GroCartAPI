using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroCartAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderItemFlashSaleProductId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FlashSaleProductId",
                table: "OrderItems",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FlashSaleProductId",
                table: "OrderItems");
        }
    }
}
