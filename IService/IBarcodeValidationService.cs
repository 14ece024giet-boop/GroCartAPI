namespace GroCartAPI.IService
{
    public class BarcodeValidationResult
    {
        public bool IsValid { get; set; }
        public string CleanBarcode { get; set; } = string.Empty;
        public string StandardType { get; set; } = "UNKNOWN"; // EAN-13, EAN-8, UPC-A, UPC-E, GTIN-14, ISBN
        public string? CountryPrefix { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public interface IBarcodeValidationService
    {
        BarcodeValidationResult Validate(string rawBarcode);
        bool IsGs1ChecksumValid(string barcode);
    }
}

