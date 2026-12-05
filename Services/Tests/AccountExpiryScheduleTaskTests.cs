using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NetworkMonitor.Objects.Repository;
using NetworkMonitor.Scheduler;
using NetworkMonitor.Scheduler.Services;
using Xunit;

namespace NetworkMonitorScheduler.Tests.Services
{
    public class AccountExpiryScheduleTaskTests
    {
        [Fact]
        public async Task PublishesAccountExpiryCheck()
        {
            var rabbitRepo = new Mock<IRabbitRepo>();
            var serviceState = new Mock<IServiceState>();
            serviceState.SetupGet(state => state.RabbitRepo).Returns(rabbitRepo.Object);

            using var provider = new ServiceCollection()
                .AddSingleton(serviceState.Object)
                .BuildServiceProvider();

            var scheduler = new AccountExpiryScheduleTask(
                NullLogger<AccountExpiryScheduleTask>.Instance,
                provider.GetRequiredService<IServiceScopeFactory>(),
                new ConfigurationBuilder().Build());

            await scheduler.ProcessInScope(provider);

            rabbitRepo.Verify(repo => repo.PublishAsync("accountExpiryCheck", null, ""), Times.Once);
        }
    }
}
