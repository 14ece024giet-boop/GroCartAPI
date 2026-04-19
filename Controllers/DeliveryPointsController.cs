using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class DeliveryPointsController : ControllerBase
{
    private readonly IDeliveryPointAddressService _service;

    public DeliveryPointsController(IDeliveryPointAddressService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var points = await _service.GetAllDeliveryPointsAsync();

        var response = new ApiResponse<IEnumerable<DeliveryPointAddress>>(
            success: true,
            message: "Delivery points retrieved successfully",
            data: points
        );

        return Ok(response);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var point = await _service.GetDeliveryPointByIdAsync(id);
        if (point == null)
        {
            return NotFound(new ApiResponse<DeliveryPointAddress>(
                success: false,
                message: "Delivery point not found"
            ));
        }

        return Ok(new ApiResponse<DeliveryPointAddress>(
            success: true,
            message: "Delivery point retrieved successfully",
            data: point
        ));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] DeliveryPointAddress dto)
    {
        await _service.AddDeliveryPointAsync(dto);

        var response = new ApiResponse<DeliveryPointAddress>(
            success: true,
            message: "Delivery point created successfully",
            data: dto
        );

        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, response);
    }



}
