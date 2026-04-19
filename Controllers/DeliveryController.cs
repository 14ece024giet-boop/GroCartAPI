using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Http;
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
