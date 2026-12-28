namespace GroCartAPI.Service
{
    public class BarcodeProductResultDto
    {
        public bool Found { get; set; }
        public string Source { get; set; } = "Master Catalog";
        public string Barcode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BrandName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string UnitSize { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public decimal SuggestedMrp { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
    }
}
