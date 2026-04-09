using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DeliveryPointController : ControllerBase
    {
        private readonly IDeliveryPointAddressService _deliveryPointAddressService;

        public DeliveryPointController(IDeliveryPointAddressService deliveryPointAddressService)
        {
            _deliveryPointAddressService = deliveryPointAddressService;
        }

        // ✅ GET method with explicit route
        [HttpPost("get-all")]
        public async Task<IActionResult> GetAllDeliveryPoints()
        {
            var deliveryPoints = await _deliveryPointAddressService.GetAllDeliveryPointsAsync();
            return Ok(new ApiResponse<IEnumerable<DeliveryPointAddress>>(true, "Delivery points retrieved successfully", deliveryPoints));
        }

        // ✅ GET method with ID route
        [HttpPost("get-by-id/{id}")]
        public async Task<IActionResult> GetDeliveryPointById(int id)
        {
            var deliveryPoint = await _deliveryPointAddressService.GetDeliveryPointByIdAsync(id);
            if (deliveryPoint == null)
                return NotFound(new ApiResponse<string>(false, "Delivery point not found"));

            return Ok(new ApiResponse<DeliveryPointAddress>(true, "Delivery point retrieved successfully", deliveryPoint));
        }

        // ✅ POST method with clear route
        [HttpPost("add")]
        public async Task<IActionResult> AddDeliveryPoint([FromBody] DeliveryPointAddress address)
        {
            if (!ModelState.IsValid)
                return BadRequest(new ApiResponse<string>(false, "Invalid input data"));

            await _deliveryPointAddressService.AddDeliveryPointAsync(address);
            return Ok(new ApiResponse<string>(true, "Delivery point added successfully"));
        }
    }
}
