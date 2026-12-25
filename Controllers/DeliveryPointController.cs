using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Delivery;
using Microsoft.AspNetCore.Authorization;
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

        [HttpGet("get-all")]
        [HttpGet]
        [HttpPost("get-all")]
        [AllowAnonymous]
        public async Task<IActionResult> GetAllDeliveryPoints([FromQuery] string? pinCode = null, [FromQuery] bool includeInactive = false)
        {
            var deliveryPoints = await _deliveryPointAddressService.GetAllAsync();
            if (!includeInactive)
            {
                deliveryPoints = deliveryPoints.Where(p => p.IsActive);
            }
            if (!string.IsNullOrWhiteSpace(pinCode))
            {
                string pin = pinCode.Trim();
                deliveryPoints = deliveryPoints.Where(p => string.Equals(p.PinCode, pin, StringComparison.OrdinalIgnoreCase));
            }
            return Ok(new ApiResponse<IEnumerable<DeliveryPointDto>>(true, "Delivery points retrieved successfully", deliveryPoints.ToList()));
        }

        [HttpPost("get-by-id/{id}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetDeliveryPointById(int id)
        {
            var deliveryPoint = await _deliveryPointAddressService.GetByIdAsync(id);
            if (deliveryPoint == null)
                return NotFound(new ApiResponse<string>(false, "Delivery point not found"));

            return Ok(new ApiResponse<DeliveryPointDto>(true, "Delivery point retrieved successfully", deliveryPoint));
        }

        [HttpPost("add")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AddDeliveryPoint([FromBody] CreateDeliveryPointDto address)
        {
            if (!ModelState.IsValid)
                return BadRequest(new ApiResponse<string>(false, "Invalid input data"));

            await _deliveryPointAddressService.AddAsync(address);
            return Ok(new ApiResponse<string>(true, "Delivery point added successfully"));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateDeliveryPoint(int id, [FromBody] UpdateDeliveryPointDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(new ApiResponse<string>(false, "Invalid input data"));

            bool ok = await _deliveryPointAddressService.UpdateAsync(id, dto);
            if (!ok)
                return NotFound(new ApiResponse<string>(false, "Delivery point not found"));

            return Ok(new ApiResponse<string>(true, "Delivery point updated successfully"));
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteDeliveryPoint(int id)
        {
            bool ok = await _deliveryPointAddressService.DeleteAsync(id);
            if (!ok)
                return NotFound(new ApiResponse<string>(false, "Delivery point not found"));

            return Ok(new ApiResponse<string>(true, "Delivery point deleted successfully"));
        }
    }
}
