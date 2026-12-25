using System;

namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class NetContentDto
    {
        public double? Value { get; set; }
        public string? Unit { get; set; } // g, kg, ml, L, pcs, Unit
    }

    /// <summary>
    /// Strict packaging extraction schema returned from the Vision AI model.
    /// Real image references are generated and attached by the backend.
    /// </summary>
    public class AiPackagingExtractionDto
    {
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string? Section { get; set; }
        public string Category { get; set; } = string.Empty;
        public NetContentDto NetContent { get; set; } = new();
        public decimal? Mrp { get; set; }
        public string? Manufacturer { get; set; }
        public string? HsnCode { get; set; }
        public string? Ingredients { get; set; }
        public string? FrontImage { get; set; }
        public string? RawUploadedFrontImage { get; set; }
        public string? BackImage { get; set; }
        public List<string> SuggestedImages { get; set; } = new();
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
        public bool ReviewRequired { get; set; } = true;
        public bool Success { get; set; } = true;
        public string? ErrorMessage { get; set; }

        // Duplicate / Existing Catalog Detection Flags
        public bool InSellerStore { get; set; }
        public int? SellerProductId { get; set; }
        public decimal? CurrentStorePrice { get; set; }
        public decimal? CurrentStoreDiscountPrice { get; set; }
        public int? CurrentStoreStock { get; set; }
        public bool InMasterDb { get; set; }
        public int? MasterProductId { get; set; }

        // Seller Allowed Section Validation Flags
        public int? SectionId { get; set; }
        public string? SectionName { get; set; }
        public bool IsSectionAllowed { get; set; } = true;
        public string? SectionRestrictionMessage { get; set; }
    }

    /// <summary>
    /// Master & Seller Store database lookup result.
    /// </summary>
    public class ProductLookupResultDto
    {
        public bool IsFound { get; set; }
        public bool InSellerStore { get; set; }
        public bool PromptPhotos { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public int? MasterProductId { get; set; }
        public int? SellerProductId { get; set; }
        public decimal? CurrentStorePrice { get; set; }
        public decimal? CurrentStoreDiscountPrice { get; set; }
        public int? CurrentStoreStock { get; set; }
        public string? ProductName { get; set; }
        public string? BrandName { get; set; }
        public string? CategoryName { get; set; }
        public string? UnitSize { get; set; }
        public decimal? Mrp { get; set; }
        public string? ImageUrl { get; set; }
        public string? BackImageUrl { get; set; }
        public string? Description { get; set; }
        public string? Manufacturer { get; set; }
        public string? HsnCode { get; set; }
        public string? Ingredients { get; set; }
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
        public string Source { get; set; } = "Master Database";

        // Seller Allowed Section Validation Flags
        public int? SectionId { get; set; }
        public string? SectionName { get; set; }
        public bool IsSectionAllowed { get; set; } = true;
        public string? SectionRestrictionMessage { get; set; }
    }

    /// <summary>
    /// Payload submitted after seller reviews and approves extracted packaging data.
    /// Persisted into dbo.MasterProducts with unique barcode enforcement.
    /// </summary>
    public class SaveMasterProductRequestDto
    {
        public string Barcode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string BrandName { get; set; } = "Generic";
        public string CategoryName { get; set; } = "General Grocery";
        public int? SectionId { get; set; }
        public string? SectionName { get; set; }
        public string UnitSize { get; set; } = "1 Unit";
        public decimal SuggestedMrp { get; set; }
        public decimal? Mrp { get; set; }
        public string? ImageUrl { get; set; }
        public string? BackImageUrl { get; set; }
        public string? Description { get; set; }
        public string? Manufacturer { get; set; }
        public string? HsnCode { get; set; }
        public string? Ingredients { get; set; }
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
    }
}

