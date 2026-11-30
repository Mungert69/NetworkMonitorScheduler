using Microsoft.Extensions.DependencyInjection;
using NetworkMonitor.Objects.ServiceMessage;
using System;
using System.Threading.Tasks;
using NetworkMonitor.Scheduler.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NetworkMonitor.BackgroundService;
namespace NetworkMonitor.Scheduler
{
    public class DataPurgeScheduleTask : ScheduledProcessor
    {
        private readonly ILogger<DataPurgeScheduleTask> _logger;
        public DataPurgeScheduleTask(ILogger<DataPurgeScheduleTask> logger, IServiceScopeFactory serviceScopeFactory, IConfiguration config) : base(serviceScopeFactory)
        {
            _logger = logger;
            string scheduleStr = config.GetValue<string>("DataPurgeSchedule") ?? "0 1 * * 0";
            updateSchedule(scheduleStr);
        }
        public override async Task ProcessInScope(IServiceProvider serviceProvider)
        {
            var serviceState = serviceProvider.GetRequiredService<IServiceState>();
            bool purgeReady = serviceState.IsMonitorDataPurgeReady;
            try
            {
                if (purgeReady)
                {
                    // Clear readiness before publishing so a fast completion reply is preserved.
                    serviceState.IsMonitorDataPurgeReady = false;
                    await serviceState.RabbitRepo.PublishAsync("dataPurge", null);
                }
                else
                {
                    var serviceObj = new MonitorDataInitObj
                    {
                        IsDataPurgeReady = true,
                        IsDataPurgeMessage = true
                    };
                    await serviceState.RabbitRepo.PublishAsync<MonitorDataInitObj>("dataCheck", serviceObj);
                }
            }
            catch (Exception ex)
            {
                if (purgeReady)
                {
                    serviceState.IsMonitorDataPurgeReady = true;
                }

                _logger.LogError(ex, "Failed to publish {Exchange} for scheduled data purge.",
                    purgeReady ? "dataPurge" : "dataCheck");
                return;
            }

            if (purgeReady)
            {
                _logger.LogInformation("Published dataPurge event.");
            }
            else
            {
                _logger.LogWarning("MonitorData has not signalled purge readiness. Published dataCheck event.");
            }
        }
    }
}
