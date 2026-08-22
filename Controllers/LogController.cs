using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LogController : ControllerBase
    {
        private readonly IErrorLogService _errorLogService;

        public LogController(IErrorLogService errorLogService)
        {
            _errorLogService = errorLogService;
        }

        [HttpPost("client-error")]
        [AllowAnonymous]
        public async Task<IActionResult> LogClientError([FromBody] ClientErrorLogDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var log = new ApiErrorLog
            {
                CorrelationId = dto.CorrelationId ?? Guid.NewGuid().ToString(),
                Timestamp = DateTime.UtcNow,
                HttpMethod = dto.HttpMethod ?? "CLIENT",
                RequestPath = dto.RequestPath ?? "/frontend",
                StatusCode = dto.StatusCode != 0 ? dto.StatusCode : 500,
                UserId = userId ?? dto.UserId,
                UserEmailOrPhone = dto.UserEmailOrPhone,
                RequestBody = dto.RequestBody,
                ResponseBody = dto.ResponseBody,
                ExceptionType = dto.ExceptionType ?? "FrontendClientError",
                ExceptionMessage = dto.ExceptionMessage,
                StackTrace = dto.StackTrace,
            };

            await _errorLogService.LogErrorAsync(log);
            return Ok(new { success = true });
        }
    }

    public class ClientErrorLogDto
    {
        public string? CorrelationId { get; set; }
        public string? HttpMethod { get; set; }
        public string? RequestPath { get; set; }
        public int StatusCode { get; set; }
        public string? UserId { get; set; }
        public string? UserEmailOrPhone { get; set; }
        public string? RequestBody { get; set; }
        public string? ResponseBody { get; set; }
        public string? ExceptionType { get; set; }
        public string? ExceptionMessage { get; set; }
        public string? StackTrace { get; set; }
    }
}

