using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public class DeliveryEvaluationResult
    {
        public bool IsDeliverable { get; set; } = true;
        public string? RestrictionReason { get; set; }
        public decimal DistanceKm { get; set; }
        public decimal MaxDeliveryRadiusKm { get; set; }
        public decimal BaseDistanceKm { get; set; }
        public decimal BaseDeliveryFee { get; set; }
        public decimal ExtraDistanceFee { get; set; }
        public decimal PerKmFeeAfterBase { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal RiderPayout { get; set; }
        public string? LocalityName { get; set; }
        public string? PinCode { get; set; }
    }

    public interface IDeliveryService
    {
        Task<DeliveryOrderDetailsDto> GetDeliveryOrderDetailsAsync(int orderId);
        Task<DeliveryFeeConfig> GetDeliveryFeeConfigAsync();
        Task<DeliveryFeeConfig> UpdateDeliveryFeeConfigAsync(decimal threshold, decimal fee);
        Task<DeliveryFeeConfig> UpdateDeliveryFeeConfigAsync(DeliveryFeeConfig updatedConfig);
        Task<decimal> CalculateDeliveryFeeAsync(decimal subtotal, string deliveryType);

        DeliveryEvaluationResult EvaluateDeliveryForStore(
            Seller? seller,
            DeliveryPointAddress? deliveryPoint,
            double? customerLat,
            double? customerLng,
            string? customerPinCode,
            decimal storeNetSubtotal,
            string? deliveryType,
            DeliveryFeeConfig config);
    }
}
