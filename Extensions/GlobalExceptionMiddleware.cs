using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GroCartAPI.Extensions
{
    public class GlobalExceptionMiddleware
    {
        private const string CorrelationIdHeader = "X-Correlation-Id";
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, IErrorLogService errorLogService)
        {
            // Enable buffering so the request stream can be read multiple times if needed
            context.Request.EnableBuffering();

            try
            {
                await _next(context);

                // Handle 400/404/401/403/500 if generated directly by endpoint without unhandled exception
                if (context.Response.StatusCode >= 400 && !context.Response.HasStarted)
                {
                    // Only log 5xx or unhandled status codes to DB to prevent table bloat
                    if (context.Response.StatusCode >= 500)
                    {
                        await LogErrorToDbAsync(context, errorLogService, null);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception occurred during request: {Path}", context.Request.Path);
                await HandleExceptionAsync(context, ex, errorLogService);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception, IErrorLogService errorLogService)
        {
            var correlationId = context.Items[CorrelationIdHeader]?.ToString() 
                ?? context.Response.Headers[CorrelationIdHeader].ToString() 
                ?? Guid.NewGuid().ToString("N");

            var statusCode = exception switch
            {
                UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
                KeyNotFoundException => StatusCodes.Status404NotFound,
                ArgumentException => StatusCodes.Status400BadRequest,
                InvalidOperationException => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status500InternalServerError
            };

            var userFriendlyMessage = exception.Message;

            var errorResponse = new
            {
                success = false,
                message = userFriendlyMessage,
                statusCode = statusCode,
                correlationId = correlationId,
                timestamp = DateTime.UtcNow
            };

            var responseJson = JsonConvert.SerializeObject(errorResponse);

            // Log full exception to Azure SQL
            await LogErrorToDbAsync(context, errorLogService, exception, statusCode, responseJson);

            // Write response
            if (!context.Response.HasStarted)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = statusCode;
                await context.Response.WriteAsync(responseJson);
            }
        }

        private async Task LogErrorToDbAsync(
            HttpContext context,
            IErrorLogService errorLogService,
            Exception? exception,
            int statusCode = 500,
            string? responseBody = null)
        {
            try
            {
                var correlationId = context.Items[CorrelationIdHeader]?.ToString() 
                    ?? context.Response.Headers[CorrelationIdHeader].ToString() 
                    ?? "unknown";

                var requestBody = await ReadAndSanitizeRequestBodyAsync(context.Request);

                var userId = context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var userPhoneOrEmail = context.User?.FindFirst(ClaimTypes.MobilePhone)?.Value 
                    ?? context.User?.FindFirst(ClaimTypes.Email)?.Value 
                    ?? context.User?.FindFirst(ClaimTypes.Name)?.Value;

                var errorLog = new ApiErrorLog
                {
                    CorrelationId = correlationId,
                    Timestamp = DateTime.UtcNow,
                    HttpMethod = context.Request.Method,
                    RequestPath = context.Request.Path.Value ?? string.Empty,
                    QueryString = context.Request.QueryString.HasValue ? context.Request.QueryString.Value : null,
                    StatusCode = statusCode,
                    UserId = userId,
                    UserEmailOrPhone = userPhoneOrEmail,
                    RequestBody = requestBody,
                    ResponseBody = responseBody,
                    ExceptionType = exception?.GetType().FullName ?? "HttpError",
                    ExceptionMessage = exception?.Message ?? $"HTTP Status Code {statusCode}",
                    StackTrace = exception?.StackTrace,
                    InnerException = exception?.InnerException?.ToString()
                };

                await errorLogService.LogErrorAsync(errorLog);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to capture transaction error log in middleware");
            }
        }

        private async Task<string?> ReadAndSanitizeRequestBodyAsync(HttpRequest request)
        {
            try
            {
                if (request.ContentLength == null || request.ContentLength == 0)
                    return null;

                request.Body.Position = 0;
                using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
                var body = await reader.ReadToEndAsync();
                request.Body.Position = 0;

                if (string.IsNullOrWhiteSpace(body))
                    return null;

                // Sanitize sensitive fields like Otp, Password, Token, Secret
                return SanitizePayload(body);
            }
            catch
            {
                return null;
            }
        }

        private string SanitizePayload(string json)
        {
            try
            {
                var pattern = @"(""(?i)(password|otp|token|secret|pin|cvv|refreshtoken)""\s*:\s*"")([^""]*)("")";
                return Regex.Replace(json, pattern, "$1******$3");
            }
            catch
            {
                return json;
            }
        }
    }
}
