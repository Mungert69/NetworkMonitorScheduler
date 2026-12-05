using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetworkMonitor.BackgroundService;
using NetworkMonitor.Scheduler.Services;
using System;
using System.Threading.Tasks;

namespace NetworkMonitor.Scheduler
{
    public class AccountExpiryScheduleTask : ScheduledProcessor
    {
        private readonly ILogger<AccountExpiryScheduleTask> _logger;

        public AccountExpiryScheduleTask(
            ILogger<AccountExpiryScheduleTask> logger,
            IServiceScopeFactory serviceScopeFactory,
            IConfiguration config) : base(serviceScopeFactory)
        {
            _logger = logger;
            string scheduleStr = config.GetValue<string>("AccountExpirySchedule") ?? "0 6 * * *";
            updateSchedule(scheduleStr);
        }

        public override async Task ProcessInScope(IServiceProvider serviceProvider)
        {
            var serviceState = serviceProvider.GetRequiredService<IServiceState>();
            try
            {
                await serviceState.RabbitRepo.PublishAsync("accountExpiryCheck", null);
                _logger.LogInformation("SCHEDULE : Published accountExpiryCheck event.");
            }
            catch (Exception e)
            {
                _logger.LogError(e, "SCHEDULE : Failed to publish accountExpiryCheck event.");
            }
        }
    }
}
