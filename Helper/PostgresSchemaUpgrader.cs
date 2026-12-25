using GroCartAPI.Database;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Helper
{
    /// <summary>
    /// Ensures Supabase / PostgreSQL cloud databases created via CreateTablesAsync() receive all new tables
    /// and columns added after initial deployment without losing existing rows.
    /// </summary>
    public static class PostgresSchemaUpgrader
    {
        public static async Task EnsureUpgradedAsync(ApplicationDbContext db)
        {
            var statements = new[]
            {
                @"CREATE TABLE IF NOT EXISTS ""Sections"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""Name"" varchar(80) NOT NULL,
                    ""Slug"" varchar(80) NOT NULL,
                    ""Description"" varchar(300) NULL,
                    ""IconName"" varchar(60) NULL,
                    ""DisplayOrder"" integer NOT NULL DEFAULT 0,
                    ""IsActive"" boolean NOT NULL DEFAULT true,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW()
                );",

                @"CREATE TABLE IF NOT EXISTS ""SellerSections"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""SellerId"" uuid NOT NULL,
                    ""SectionId"" integer NOT NULL,
                    ""AllowedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""AllowedBy"" varchar(450) NULL
                );",
                @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SellerSections_SellerId_SectionId"" ON ""SellerSections"" (""SellerId"", ""SectionId"");",

                @"CREATE TABLE IF NOT EXISTS ""SellerDeliveryZones"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""SellerId"" uuid NOT NULL,
                    ""DeliveryPointId"" integer NOT NULL,
                    ""AllowedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""AllowedBy"" varchar(450) NULL
                );",
                @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_SellerDeliveryZones_SellerId_DeliveryPointId"" ON ""SellerDeliveryZones"" (""SellerId"", ""DeliveryPointId"");",

                @"CREATE TABLE IF NOT EXISTS ""MasterProducts"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""Name"" varchar(200) NOT NULL,
                    ""Barcode"" varchar(50) NULL,
                    ""ImageUrl"" text NULL,
                    ""CategoryId"" integer NOT NULL,
                    ""BrandId"" integer NOT NULL,
                    ""SuggestedMrp"" numeric(18,2) NULL,
                    ""UnitSize"" varchar(50) NULL,
                    ""Description"" varchar(1000) NULL,
                    ""IsApprovedByAdmin"" boolean NOT NULL DEFAULT true,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""UpdatedAt"" timestamp with time zone NULL,
                    ""BackImageUrl"" text NULL,
                    ""BatchNumber"" varchar(100) NULL,
                    ""ConfidenceScore"" double precision NOT NULL DEFAULT 0,
                    ""ExpiryDate"" varchar(50) NULL,
                    ""HsnCode"" varchar(50) NULL,
                    ""ImageLicense"" varchar(100) NULL,
                    ""ImageSource"" varchar(100) NULL,
                    ""Ingredients"" varchar(1000) NULL,
                    ""LastVerifiedAt"" timestamp with time zone NULL,
                    ""Manufacturer"" varchar(200) NULL,
                    ""MfgDate"" varchar(50) NULL,
                    ""ProvenanceJson"" text NULL,
                    ""VerificationStatus"" varchar(50) NOT NULL DEFAULT '',
                    ""CommissionPercent"" numeric(5,2) NULL
                );",

                @"CREATE TABLE IF NOT EXISTS ""StagedProducts"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""RawName"" varchar(300) NOT NULL,
                    ""Barcode"" varchar(100) NULL,
                    ""ResolvedTitle"" varchar(300) NULL,
                    ""BrandName"" varchar(150) NULL,
                    ""CategoryName"" varchar(150) NULL,
                    ""UnitSize"" varchar(50) NULL,
                    ""SuggestedMrp"" numeric(18,2) NULL,
                    ""CostPrice"" numeric(18,2) NULL,
                    ""ImageUrl"" varchar(1000) NULL,
                    ""Description"" varchar(1000) NULL,
                    ""Source"" varchar(100) NULL,
                    ""Status"" varchar(50) NOT NULL DEFAULT 'Pending',
                    ""RowNumber"" integer NOT NULL DEFAULT 0,
                    ""MasterProductId"" integer NULL,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""EnrichedAt"" timestamp with time zone NULL,
                    ""ApprovedAt"" timestamp with time zone NULL
                );",

                @"CREATE TABLE IF NOT EXISTS ""SearchSynonyms"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""Keyword"" varchar(100) NOT NULL,
                    ""Synonyms"" varchar(500) NOT NULL,
                    ""IsActive"" boolean NOT NULL DEFAULT true,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW()
                );",
                @"CREATE INDEX IF NOT EXISTS ""IX_SearchSynonyms_Keyword"" ON ""SearchSynonyms"" (""Keyword"");",

                @"CREATE TABLE IF NOT EXISTS ""FlashSales"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""Title"" text NOT NULL DEFAULT 'Super Saver Deals',
                    ""BadgeText"" text NOT NULL DEFAULT '⚡ FLASH SALE',
                    ""StartTime"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""EndTime"" timestamp with time zone NOT NULL DEFAULT NOW(),
                    ""ClaimedPercentage"" integer NOT NULL DEFAULT 85,
                    ""MinDiscountPercent"" numeric(18,2) NOT NULL DEFAULT 15.00,
                    ""MaxItems"" integer NOT NULL DEFAULT 10,
                    ""IsActive"" boolean NOT NULL DEFAULT true,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW()
                );",

                @"CREATE TABLE IF NOT EXISTS ""FlashSaleProducts"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""FlashSaleId"" integer NOT NULL,
                    ""ProductId"" integer NOT NULL,
                    ""DealPrice"" numeric(18,2) NULL,
                    ""AllocatedQuantity"" integer NOT NULL DEFAULT 50,
                    ""SoldQuantity"" integer NOT NULL DEFAULT 0,
                    ""MaxPerUser"" integer NOT NULL DEFAULT 1,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW()
                );",

                @"CREATE TABLE IF NOT EXISTS ""DeliveryFeeConfigs"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""FreeDeliveryThreshold"" numeric(18,2) NOT NULL DEFAULT 499.00,
                    ""StandardDeliveryFee"" numeric(18,2) NOT NULL DEFAULT 20.00,
                    ""BaseDistanceKm"" numeric(10,2) NOT NULL DEFAULT 2.00,
                    ""PerKmFeeAfterBase"" numeric(18,2) NOT NULL DEFAULT 6.00,
                    ""MaxDeliveryRadiusKm"" numeric(10,2) NOT NULL DEFAULT 5.00,
                    ""RoadWindingFactor"" numeric(10,2) NOT NULL DEFAULT 1.25,
                    ""MinRiderPayout"" numeric(18,2) NOT NULL DEFAULT 25.00,
                    ""DefaultProductCommissionPercent"" numeric(5,2) NOT NULL DEFAULT 5.00,
                    ""MaxRiderCodLimit"" numeric(18,2) NOT NULL DEFAULT 2000.00,
                    ""FreeOverBaseDistanceOnly"" boolean NOT NULL DEFAULT true,
                    ""ChargeRoundUpPerKm"" boolean NOT NULL DEFAULT true,
                    ""IsActive"" boolean NOT NULL DEFAULT true,
                    ""UpdatedAt"" timestamp with time zone NOT NULL DEFAULT NOW()
                );",

                @"CREATE TABLE IF NOT EXISTS ""Wallets"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""UserId"" varchar(450) NOT NULL,
                    ""Balance"" numeric(18,2) NOT NULL DEFAULT 0,
                    ""CodCashInHand"" numeric(18,2) NOT NULL DEFAULT 0,
                    ""IsFrozen"" boolean NOT NULL DEFAULT false,
                    ""UpdatedAt"" timestamp with time zone NOT NULL DEFAULT NOW()
                );",
                @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Wallets_UserId"" ON ""Wallets"" (""UserId"");",

                @"CREATE TABLE IF NOT EXISTS ""WalletTransactions"" (
                    ""Id"" SERIAL PRIMARY KEY,
                    ""WalletId"" integer NOT NULL,
                    ""OrderId"" integer NULL,
                    ""Category"" varchar(40) NOT NULL,
                    ""Direction"" varchar(16) NOT NULL,
                    ""Amount"" numeric(18,2) NOT NULL DEFAULT 0,
                    ""BalanceAfter"" numeric(18,2) NOT NULL DEFAULT 0,
                    ""CodCashAfter"" numeric(18,2) NOT NULL DEFAULT 0,
                    ""Note"" varchar(300) NULL,
                    ""CreatedByUserId"" varchar(450) NULL,
                    ""CreatedAt"" timestamp with time zone NOT NULL DEFAULT NOW()
                );",
                @"CREATE INDEX IF NOT EXISTS ""IX_WalletTransactions_WalletId"" ON ""WalletTransactions"" (""WalletId"");",
                @"CREATE INDEX IF NOT EXISTS ""IX_WalletTransactions_OrderId"" ON ""WalletTransactions"" (""OrderId"");",

                // Categories additions
                @"ALTER TABLE ""Categories"" ADD COLUMN IF NOT EXISTS ""SectionId"" integer NULL;",
                @"ALTER TABLE ""Categories"" ADD COLUMN IF NOT EXISTS ""HighMarginPercent"" numeric(5,2) NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Categories"" ADD COLUMN IF NOT EXISTS ""MinMarginPercent"" numeric(5,2) NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Categories"" ADD COLUMN IF NOT EXISTS ""ProfileType"" integer NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Categories"" ADD COLUMN IF NOT EXISTS ""TargetMarginPercent"" numeric(5,2) NOT NULL DEFAULT 0;",

                // Products additions
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""Barcode"" varchar(50) NULL;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""CostPrice"" numeric(18,2) NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""IsApprovedByAdmin"" boolean NOT NULL DEFAULT true;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""IsMasterProduct"" boolean NOT NULL DEFAULT false;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""MinMarginPercent"" numeric(5,2) NULL;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""ReorderThreshold"" integer NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""StockQuantity"" integer NOT NULL DEFAULT 100;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""SuggestedMrp"" numeric(18,2) NULL;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""BatchNumber"" varchar(50) NULL;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""ExpiryDate"" timestamp with time zone NULL;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""MasterProductId"" integer NULL;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""MfgDate"" timestamp with time zone NULL;",
                @"ALTER TABLE ""Products"" ADD COLUMN IF NOT EXISTS ""CommissionPercent"" numeric(5,2) NULL;",

                // MasterProducts column upgrades (if table pre-existed)
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""BackImageUrl"" text NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""BatchNumber"" varchar(100) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""ConfidenceScore"" double precision NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""ExpiryDate"" varchar(50) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""HsnCode"" varchar(50) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""ImageLicense"" varchar(100) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""ImageSource"" varchar(100) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""Ingredients"" varchar(1000) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""LastVerifiedAt"" timestamp with time zone NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""Manufacturer"" varchar(200) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""MfgDate"" varchar(50) NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""ProvenanceJson"" text NULL;",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""VerificationStatus"" varchar(50) NOT NULL DEFAULT '';",
                @"ALTER TABLE ""MasterProducts"" ADD COLUMN IF NOT EXISTS ""CommissionPercent"" numeric(5,2) NULL;",

                // Orders & OrderItems additions
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""CheckoutBatchId"" varchar(64) NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""SellerId"" uuid NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""RiderId"" varchar(450) NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""RiderName"" varchar(120) NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""RiderPhone"" varchar(32) NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""RiderPayout"" numeric(18,2) NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""PlatformCommission"" numeric(18,2) NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""SellerEarning"" numeric(18,2) NOT NULL DEFAULT 0;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""IsSettledToWallets"" boolean NOT NULL DEFAULT false;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""IsStockDeducted"" boolean NOT NULL DEFAULT false;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""DistanceKm"" numeric(10,2) NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""DeliveryPinCode"" varchar(12) NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""StoreReadyAt"" timestamp with time zone NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""RiderAssignedAt"" timestamp with time zone NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""PickedUpAt"" timestamp with time zone NULL;",
                @"ALTER TABLE ""Orders"" ADD COLUMN IF NOT EXISTS ""DeliveredAt"" timestamp with time zone NULL;",
                @"ALTER TABLE ""OrderItems"" ADD COLUMN IF NOT EXISTS ""FlashSaleProductId"" integer NULL;",

                // Sellers, UserAddresses, DeliveryPointAddresses additions
                @"ALTER TABLE ""Sellers"" ADD COLUMN IF NOT EXISTS ""City"" varchar(80) NULL;",
                @"ALTER TABLE ""Sellers"" ADD COLUMN IF NOT EXISTS ""DeliveryRadiusKm"" numeric(10,2) NULL;",
                @"ALTER TABLE ""Sellers"" ADD COLUMN IF NOT EXISTS ""Latitude"" double precision NULL;",
                @"ALTER TABLE ""Sellers"" ADD COLUMN IF NOT EXISTS ""Longitude"" double precision NULL;",
                @"ALTER TABLE ""Sellers"" ADD COLUMN IF NOT EXISTS ""PinCode"" varchar(12) NULL;",
                @"ALTER TABLE ""Sellers"" ADD COLUMN IF NOT EXISTS ""RestrictToAllowedZones"" boolean NOT NULL DEFAULT false;",

                @"ALTER TABLE ""UserAddresses"" ADD COLUMN IF NOT EXISTS ""Latitude"" double precision NULL;",
                @"ALTER TABLE ""UserAddresses"" ADD COLUMN IF NOT EXISTS ""Longitude"" double precision NULL;",
                @"ALTER TABLE ""UserAddresses"" ADD COLUMN IF NOT EXISTS ""PinCode"" varchar(12) NULL;",

                @"ALTER TABLE ""DeliveryPointAddresses"" ADD COLUMN IF NOT EXISTS ""City"" varchar(80) NULL;",
                @"ALTER TABLE ""DeliveryPointAddresses"" ADD COLUMN IF NOT EXISTS ""IsActive"" boolean NOT NULL DEFAULT false;",
                @"ALTER TABLE ""DeliveryPointAddresses"" ADD COLUMN IF NOT EXISTS ""Latitude"" double precision NULL;",
                @"ALTER TABLE ""DeliveryPointAddresses"" ADD COLUMN IF NOT EXISTS ""Longitude"" double precision NULL;",
                @"ALTER TABLE ""DeliveryPointAddresses"" ADD COLUMN IF NOT EXISTS ""PinCode"" varchar(12) NULL;",

                // DeliveryFeeConfigs additions
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""BaseDistanceKm"" numeric(10,2) NOT NULL DEFAULT 2.00;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""PerKmFeeAfterBase"" numeric(18,2) NOT NULL DEFAULT 6.00;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""MaxDeliveryRadiusKm"" numeric(10,2) NOT NULL DEFAULT 5.00;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""RoadWindingFactor"" numeric(10,2) NOT NULL DEFAULT 1.25;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""MinRiderPayout"" numeric(18,2) NOT NULL DEFAULT 25.00;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""FreeOverBaseDistanceOnly"" boolean NOT NULL DEFAULT true;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""ChargeRoundUpPerKm"" boolean NOT NULL DEFAULT true;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""DefaultProductCommissionPercent"" numeric(5,2) NOT NULL DEFAULT 5.00;",
                @"ALTER TABLE ""DeliveryFeeConfigs"" ADD COLUMN IF NOT EXISTS ""MaxRiderCodLimit"" numeric(18,2) NOT NULL DEFAULT 2000.00;",
            };

            foreach (var sql in statements)
            {
                try
                {
                    await db.Database.ExecuteSqlRawAsync(sql);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[PostgresSchemaUpgrader Notice] {ex.Message}");
                }
            }

            Console.WriteLine("[Database] PostgreSQL schema upgrade check complete.");
        }
    }
}
