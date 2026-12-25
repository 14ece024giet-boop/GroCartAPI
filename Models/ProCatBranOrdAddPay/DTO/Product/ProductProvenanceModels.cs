using System;
using System.Collections.Generic;

namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    /// <summary>
    /// Tracks individual field provenance, data source, confidence score, and verification status.
    /// </summary>
    public class FieldProvenance<T>
    {
        public T? Value { get; set; }

        /// <summary>
        /// Source identifier: "master_database", "package_ocr", "external_database", "ai_normalized", "user_input"
        /// </summary>
        public string Source { get; set; } = "unknown";

        /// <summary>
        /// Confidence score between 0.00 and 1.00
        /// </summary>
        public double Confidence { get; set; } = 0.0;

        /// <summary>
        /// Status: "verified", "ocr_confirmed", "unverified", "conflicting"
        /// </summary>
        public string VerificationStatus { get; set; } = "unverified";

        /// <summary>
        /// Details if a discrepancy between sources was detected
        /// </summary>
        public string? ConflictNote { get; set; }
    }

    /// <summary>
    /// Represents a detected conflict between two data sources for a specific field.
    /// </summary>
    public class FieldConflict
    {
        public string FieldName { get; set; } = string.Empty;
        public string SourceA { get; set; } = string.Empty;
        public string ValueA { get; set; } = string.Empty;
        public string SourceB { get; set; } = string.Empty;
        public string ValueB { get; set; } = string.Empty;
        public string Resolution { get; set; } = string.Empty;
    }

    /// <summary>
    /// Candidate product extracted from an external provider (e.g. OpenFoodFacts, GS1).
    /// </summary>
    public class ExternalProductCandidate
    {
        public string ProviderName { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string? Brand { get; set; }
        public string? Category { get; set; }
        public string? UnitSize { get; set; }
        public decimal? SuggestedMrp { get; set; }
        public string? ImageUrl { get; set; }
        public string? ImageLicense { get; set; }
        public string? Description { get; set; }
        public string? Manufacturer { get; set; }
        public string? Ingredients { get; set; }
        public string? ExpiryDate { get; set; }
        public double Confidence { get; set; } = 0.8;
    }

    /// <summary>
    /// Physical packaging facts read directly via OCR & Vision analysis.
    /// </summary>
    public class OcrPackageExtractionResult
    {
        public bool Success { get; set; }
        public string? PrintedMrp { get; set; }
        public decimal? NumericMrp { get; set; }
        public string? NetWeightOrQuantity { get; set; }
        public string? BrandName { get; set; }
        public string? ProductVariantTitle { get; set; }
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
        public string? Ingredients { get; set; }
        public string? Manufacturer { get; set; }
        public string? RawOcrText { get; set; }
        public double OcrConfidence { get; set; } = 0.95;
    }

    /// <summary>
    /// Complete unified response payload returned by the identification & enrichment pipeline.
    /// </summary>
    public class ProductEnrichmentResultDto
    {
        public bool Success { get; set; }
        public bool ExistsInMasterDb { get; set; }
        public int? MasterProductId { get; set; }

        public string Barcode { get; set; } = string.Empty;
        public string BarcodeType { get; set; } = "EAN-13"; // EAN-13, UPC-A, etc.
        public bool IsBarcodeValid { get; set; }

        public string OverallVerificationStatus { get; set; } = "unverified"; // "verified", "partially_verified", "needs_ocr", "conflict_detected"
        public double OverallConfidence { get; set; } = 0.0;
        public bool RequiresOcr { get; set; } = false;
        public List<string> MissingFields { get; set; } = new();
        public List<FieldConflict> Conflicts { get; set; } = new();

        // Field-level Provenance Attributes
        public FieldProvenance<string> ProductName { get; set; } = new();
        public FieldProvenance<string> BrandName { get; set; } = new();
        public FieldProvenance<string> CategoryName { get; set; } = new();
        public FieldProvenance<string> UnitSize { get; set; } = new();
        public FieldProvenance<decimal> Mrp { get; set; } = new();
        public FieldProvenance<string> ImageUrl { get; set; } = new();
        public FieldProvenance<string> Manufacturer { get; set; } = new();
        public FieldProvenance<string> MfgDate { get; set; } = new();
        public FieldProvenance<string> ExpiryDate { get; set; } = new();
        public FieldProvenance<string> BatchNumber { get; set; } = new();
        public FieldProvenance<string> Ingredients { get; set; } = new();
        public FieldProvenance<string> Description { get; set; } = new();

        public DateTime? LastVerifiedAt { get; set; }
        public string? PrimarySource { get; set; }
    }

    /// <summary>
    /// Request payload when committing verified product data into dbo.MasterProducts.
    /// </summary>
    public class CommitMasterProductRequestDto
    {
        public string Barcode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BrandName { get; set; } = "Generic";
        public string CategoryName { get; set; } = "General Grocery";
        public string UnitSize { get; set; } = "1 Unit";
        public decimal SuggestedMrp { get; set; }
        public string? ImageUrl { get; set; }
        public string? Description { get; set; }
        public string? Manufacturer { get; set; }
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
        public string? Ingredients { get; set; }
        public double ConfidenceScore { get; set; } = 0.95;
        public string VerificationStatus { get; set; } = "verified";
    }
}

