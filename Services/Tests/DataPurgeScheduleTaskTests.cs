using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NetworkMonitor.Objects.Repository;
using NetworkMonitor.Objects.ServiceMessage;
using NetworkMonitor.Scheduler;
using NetworkMonitor.Scheduler.Services;
using Xunit;

namespace NetworkMonitorScheduler.Tests.Services
{
    public class DataPurgeScheduleTaskTests
    {
        private readonly Mock<IRabbitRepo> _rabbitRepo = new();
        private readonly Mock<IServiceState> _serviceState = new();

        public DataPurgeScheduleTaskTests()
        {
            _serviceState.SetupGet(state => state.RabbitRepo).Returns(_rabbitRepo.Object);
            _serviceState.SetupProperty(state => state.IsMonitorDataPurgeReady, true);
        }

        [Fact]
        public async Task FailedPurgePublishRestoresReadiness()
        {
            var publish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _rabbitRepo.Setup(repo => repo.PublishAsync("dataPurge", null, "")).Returns(publish.Task);

            var run = RunScheduledPurge();
            Assert.False(run.IsCompleted);
            Assert.False(_serviceState.Object.IsMonitorDataPurgeReady);

            publish.SetException(new InvalidOperationException("Publish failed"));
            await run;

            Assert.True(_serviceState.Object.IsMonitorDataPurgeReady);
        }

        [Fact]
        public async Task FastPurgeCompletionReplyPreservesReadiness()
        {
            _rabbitRepo.Setup(repo => repo.PublishAsync("dataPurge", null, ""))
                .Callback(() => _serviceState.Object.IsMonitorDataPurgeReady = true)
                .Returns(Task.CompletedTask);

            await RunScheduledPurge();

            Assert.True(_serviceState.Object.IsMonitorDataPurgeReady);
            _rabbitRepo.Verify(repo => repo.PublishAsync("dataPurge", null, ""), Times.Once);
        }

        [Fact]
        public async Task SchedulerAwaitsDataCheckWhenPurgeIsNotReady()
        {
            _serviceState.Object.IsMonitorDataPurgeReady = false;
            var publish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _rabbitRepo.Setup(repo => repo.PublishAsync<MonitorDataInitObj>(
                    "dataCheck", It.Is<MonitorDataInitObj>(request => request.IsDataPurgeMessage), ""))
                .Returns(publish.Task);

            var run = RunScheduledPurge();
            Assert.False(run.IsCompleted);

            publish.SetResult();
            await run;

            Assert.False(_serviceState.Object.IsMonitorDataPurgeReady);
            _rabbitRepo.Verify(repo => repo.PublishAsync<MonitorDataInitObj>(
                "dataCheck", It.Is<MonitorDataInitObj>(request => request.IsDataPurgeMessage), ""), Times.Once);
            _rabbitRepo.VerifyNoOtherCalls();
        }

        private async Task RunScheduledPurge()
        {
            using var provider = new ServiceCollection()
                .AddSingleton(_serviceState.Object)
                .BuildServiceProvider();
            var scheduler = new DataPurgeScheduleTask(
                NullLogger<DataPurgeScheduleTask>.Instance,
                provider.GetRequiredService<IServiceScopeFactory>(),
                new ConfigurationBuilder().Build());

            await scheduler.ProcessInScope(provider);
        }
    }
}
