using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroCartAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddProductMasterColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'Barcode')
                    ALTER TABLE [Products] ADD [Barcode] nvarchar(50) NULL;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'CostPrice')
                    ALTER TABLE [Products] ADD [CostPrice] decimal(18,2) NOT NULL DEFAULT 0.0;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'IsApprovedByAdmin')
                    ALTER TABLE [Products] ADD [IsApprovedByAdmin] bit NOT NULL DEFAULT 1;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'IsMasterProduct')
                    ALTER TABLE [Products] ADD [IsMasterProduct] bit NOT NULL DEFAULT 0;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'MinMarginPercent')
                    ALTER TABLE [Products] ADD [MinMarginPercent] decimal(5,2) NULL;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'ReorderThreshold')
                    ALTER TABLE [Products] ADD [ReorderThreshold] int NOT NULL DEFAULT 0;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'StockQuantity')
                    ALTER TABLE [Products] ADD [StockQuantity] int NOT NULL DEFAULT 100;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Products') AND name = 'SuggestedMrp')
                    ALTER TABLE [Products] ADD [SuggestedMrp] decimal(18,2) NULL;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Categories') AND name = 'HighMarginPercent')
                    ALTER TABLE [Categories] ADD [HighMarginPercent] decimal(5,2) NOT NULL DEFAULT 0.0;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Categories') AND name = 'MinMarginPercent')
                    ALTER TABLE [Categories] ADD [MinMarginPercent] decimal(5,2) NOT NULL DEFAULT 0.0;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Categories') AND name = 'ProfileType')
                    ALTER TABLE [Categories] ADD [ProfileType] int NOT NULL DEFAULT 0;

                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Categories') AND name = 'TargetMarginPercent')
                    ALTER TABLE [Categories] ADD [TargetMarginPercent] decimal(5,2) NOT NULL DEFAULT 0.0;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Barcode", table: "Products");
            migrationBuilder.DropColumn(name: "IsApprovedByAdmin", table: "Products");
            migrationBuilder.DropColumn(name: "IsMasterProduct", table: "Products");
            migrationBuilder.DropColumn(name: "SuggestedMrp", table: "Products");
        }
    }
}
