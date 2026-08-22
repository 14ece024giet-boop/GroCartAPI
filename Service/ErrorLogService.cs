using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace GroCartAPI.Service
{
    public class ErrorLogService : IErrorLogService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ErrorLogService> _logger;

        public ErrorLogService(IServiceScopeFactory scopeFactory, ILogger<ErrorLogService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task LogErrorAsync(ApiErrorLog errorLog)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                dbContext.ApiErrorLogs.Add(errorLog);
                await dbContext.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Fallback to console / file logger if DB write fails
                _logger.LogError(ex, "Failed to write error log to database for CorrelationId: {CorrelationId}", errorLog.CorrelationId);
            }
        }
    }
}
