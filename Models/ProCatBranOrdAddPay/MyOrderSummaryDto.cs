using GroCartAPI.Models.Constants;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class MyOrderItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ProductImage { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice => Quantity * UnitPrice;
    }

    public class MyOrderSummaryDto
    {
        public int Id { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }
        public string FormattedDate { get; set; } = string.Empty;
        public string FormattedTime { get; set; } = string.Empty;
        public OrderStatus Status { get; set; }
        public string StatusText { get; set; } = string.Empty;
        public string StatusColor { get; set; } = string.Empty;
        public string DeliveryType { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal Discount { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal TotalAmount { get; set; }
        public int ItemCount { get; set; }
        public string ItemsSummary { get; set; } = string.Empty;
        public string? DeliveryAddress { get; set; }
        public string? OrderQRCode { get; set; }
        public string? CheckoutBatchId { get; set; }
        public string? StoreName { get; set; }
        public string? SectionName { get; set; }
        public string? RiderName { get; set; }
        public string? RiderPhone { get; set; }
        public string? DeliveryPin { get; set; }
        public List<MyOrderItemDto> Items { get; set; } = new();
    }

    public class PaginatedOrdersDto
    {
        public List<MyOrderSummaryDto> Orders { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public bool HasMore { get; set; }
    }
}
