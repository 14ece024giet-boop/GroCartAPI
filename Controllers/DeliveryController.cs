using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DeliveryController : ControllerBase
    {
        private readonly IDeliveryService _deliveryService;

        public DeliveryController(IDeliveryService deliveryService)
        {
            _deliveryService = deliveryService;
        }

        [HttpGet("fee-config")]
        public async Task<IActionResult> GetDeliveryFeeConfig()
        {
            var config = await _deliveryService.GetDeliveryFeeConfigAsync();
            return Ok(new { success = true, data = config });
        }

        [HttpPut("fee-config")]
        public async Task<IActionResult> UpdateDeliveryFeeConfig([FromBody] DeliveryFeeConfig request)
        {
            if (request.FreeDeliveryThreshold < 0 || request.StandardDeliveryFee < 0)
            {
                return BadRequest(new { success = false, message = "Threshold and delivery fee cannot be negative." });
            }

            var updated = await _deliveryService.UpdateDeliveryFeeConfigAsync(request.FreeDeliveryThreshold, request.StandardDeliveryFee);
            return Ok(new { success = true, message = "Delivery fee configuration updated successfully.", data = updated });
        }

        [HttpPost("order-details")]
        public async Task<IActionResult> GetOrderDetails([FromBody] OrderIdRequest request)
        {
            var result = await _deliveryService.GetDeliveryOrderDetailsAsync(request.OrderId);

            if (result == null)
            {
                return NotFound(new { success = false, message = "Order not found." });
            }

            return Ok(new { success = true, data = result });
        }
    }
}
