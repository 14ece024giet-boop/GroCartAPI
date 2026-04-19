using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserController : ControllerBase
    {
        private readonly IUserAddressService _userAddressService;

        public UserController(IUserAddressService userAddressService)
        {
            _userAddressService = userAddressService;
        }

        // POST: api/user/{userId}/addresses
        [HttpPost("{userId}/addresses")]
        public async Task<IActionResult> CreateAddress(string userId, [FromBody] CreateUserAddressDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(new ApiResponse<string>(false, "Invalid input data"));

            var addressId = await _userAddressService.CreateAddressAsync(dto, userId);
            var response = new ApiResponse<int>(true, "Address created successfully", addressId);
            return Ok(response);
        }

        // GET: api/user/{userId}
        [HttpPost("{userId}", Name = "GetUserAddress-byId")]
        [ActionName("GetUserAddress-ById")]
        public async Task<IActionResult> GetAddressById(string userId)
        {
            var address = await _userAddressService.GetAddressByIdAsync(userId);
            if (address == null)
                return NotFound(new ApiResponse<string>(false, "Address not found"));

            return Ok(new ApiResponse<UserAddressDto>(true, "Address retrieved successfully", address));
        }

        [HttpPost("GetUserAddress", Name = "GetUserAddress")]
        public async Task<IActionResult> GetAddressById()
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            var address = await _userAddressService.GetAddressByIdAsync(userId);
            if (address == null)
                return NotFound(new ApiResponse<string>(false, "Address not found"));

            return Ok(new ApiResponse<UserAddressDto>(true, "Address retrieved successfully", address));
        }
        // PUT: api/user/{userId}/addresses
        [HttpPut("{userId}/addresses")]
        public async Task<IActionResult> UpdateAddress(string userId, [FromBody] CreateUserAddressDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(new ApiResponse<string>(false, "Invalid input data"));

            await _userAddressService.UpdateAddressAsync(dto, userId);
            return Ok(new ApiResponse<string>(true, "Address updated successfully"));
        }

        // DELETE: api/user/{userId}/addresses/{id}
        [HttpDelete("{userId}/addresses/{id}")]
        public async Task<IActionResult> DeleteAddress(string userId, int id)
        {
            await _userAddressService.DeleteAddressAsync(id, userId);
            return Ok(new ApiResponse<string>(true, "Address deleted successfully"));
        }
    }

}
