using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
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
        public async Task<IActionResult> GetAllDeliveryPoints()
        {
            var deliveryPoints = await _deliveryPointAddressService.GetAllAsync();
            return Ok(new ApiResponse<IEnumerable<DeliveryPointDto>>(true, "Delivery points retrieved successfully", deliveryPoints));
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
    }
}
