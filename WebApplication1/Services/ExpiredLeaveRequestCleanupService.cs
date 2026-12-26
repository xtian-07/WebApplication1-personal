using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Services
{
    public class ExpiredLeaveRequestCleanupService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ExpiredLeaveRequestCleanupService> _logger;

        public ExpiredLeaveRequestCleanupService(
            IServiceScopeFactory scopeFactory,
            ILogger<ExpiredLeaveRequestCleanupService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await DeleteExpiredRequests(stoppingToken);

                var now = DateTime.Now;
                var nextRun = now.Date.AddDays(1);
                await Task.Delay(nextRun - now, stoppingToken);
            }
        }

        private async Task DeleteExpiredRequests(CancellationToken stoppingToken)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var today = DateOnly.FromDateTime(DateTime.Today);
                var expiredRequests = await context.LeaveRequests
                    .Where(l => l.DateofEndLeave < today &&
                                (l.Status == "Accepted" || l.Status == "Rejected"))
                    .ToListAsync(stoppingToken);

                if (expiredRequests.Count == 0)
                {
                    return;
                }

                context.LeaveRequests.RemoveRange(expiredRequests);
                await context.SaveChangesAsync(stoppingToken);
                _logger.LogInformation("Deleted {Count} expired leave requests.", expiredRequests.Count);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Failed to delete expired leave requests.");
            }
        }
    }
}
