using NetworkMonitor.Scheduler;
using NetworkMonitor.Objects;
using NetworkMonitor.Scheduler.Services;
using NetworkMonitor.Objects.Factory;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using HostInitActions;
using NetworkMonitor.Objects.Repository;
using NetworkMonitor.Objects.ServiceMessage;
using NetworkMonitor.Utils;
using NetworkMonitor.Utils.Helpers;

namespace NetworkMonitor
{
    public class Startup
    {
        private readonly CancellationTokenSource _cancellationTokenSource;
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        public Startup(IConfiguration configuration)
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
        {
            _cancellationTokenSource = new CancellationTokenSource();
            Configuration = configuration;
        }
        public IConfiguration Configuration { get; }
        private IServiceCollection _services;
        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            _services = services;
            services.AddLogging(builder =>
              {
                  builder.AddSimpleConsole(options =>
                       {
                           options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
                           options.IncludeScopes = true;
                       });
              });

            services.AddSingleton<ISystemParamsHelper, SystemParamsHelper>();
            services.AddSingleton<SystemParams>(sp =>
{
    var systemParamsHelper = sp.GetRequiredService<ISystemParamsHelper>();
    return systemParamsHelper.GetSystemParams();
});
            services.AddSingleton<IHostedService, DataSaveScheduleTask>();
            services.AddSingleton<IHostedService, MonitorCheckScheduleTask>();
            services.AddSingleton<IHostedService, AlertScheduleTask>();
            services.AddSingleton<IHostedService, PredictScheduleTask>();
            services.AddSingleton<IHostedService, PingScheduleTask>();
            services.AddSingleton<IHostedService, PaymentScheduleTask>();
            services.AddSingleton<IHostedService, DataCheckScheduleTask>();
            services.AddSingleton<IHostedService, DataPurgeScheduleTask>();
            services.AddSingleton<IHostedService, AccountExpiryScheduleTask>();
            services.AddSingleton<IHostedService, ReportScheduleTask>();
            services.AddSingleton<IHostedService, HealthCheckScheduleTask>();
            services.AddSingleton<IHostedService, ResetScheduleTask>();
            services.AddSingleton<IHostedService, AIScheduleTask>();
            services.AddSingleton<RabbitRepo>();
            services.AddSingleton<BackendMessageSignatureService>(sp => new BackendMessageSignatureService(
                Configuration,
                sp.GetRequiredService<ILogger<BackendMessageSignatureService>>()));
            services.AddSingleton<IBackendMessageSignatureService>(sp => sp.GetRequiredService<BackendMessageSignatureService>());
            services.AddSingleton<IProcessorCommandSigner, EcdsaProcessorCommandSigner>();
            services.AddSingleton<IBackendMessageSignatureVerifier, BackendMessageSignatureVerifier>();
            services.AddSingleton<IBackendMessageHmacService, BackendMessageHmacService>();
            services.AddSingleton<IRabbitRepo>(sp => new BackendSignedRabbitRepo(
                new BackendHmacRabbitRepo(
                    sp.GetRequiredService<RabbitRepo>(),
                    sp.GetRequiredService<IBackendMessageHmacService>()),
                sp.GetRequiredService<IBackendMessageSignatureService>(),
                sp.GetRequiredService<IProcessorCommandSigner>()));
            services.AddSingleton<IFileRepo, FileRepo>(
                 provider =>
                 {
                     return new FileRepo(false, "./state/networkmonitorscheduler");
                 }
             );
            services.AddSingleton<IRabbitListener, RabbitListener>();
            services.AddSingleton<IServiceState, ServiceState>();
            services.AddSingleton<IProcessorStateRabbitListner, ProcessorStateRabbitListner>();
            services.AddSingleton<IProcessorState, ProcessorState>();

            services.AddSingleton(_cancellationTokenSource);
            services.Configure<HostOptions>(s => s.ShutdownTimeout = TimeSpan.FromSeconds(30));
            services.AddControllers();
            services.AddAsyncServiceInitialization()
                .AddInitAction<IRabbitRepo>(async (rabbitRepo) =>
                    {
                        await rabbitRepo.ConnectAndSetUp(_cancellationTokenSource.Token);
                    })
                .AddInitAction<IServiceState>(async (serviceState) =>
                   {
                       await serviceState.Init();
                   })
                .AddInitAction<IRabbitListener>(async (rabbitListener) =>
                    {
                        await rabbitListener.Setup(_cancellationTokenSource.Token);
                    })
                .AddInitAction<IProcessorStateRabbitListner>(async (processorStateRabbitListener) =>
                    {
                        await processorStateRabbitListener.Setup(_cancellationTokenSource.Token);
                    });
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env, IHostApplicationLifetime appLifetime)
        {
            appLifetime.ApplicationStopping.Register(() =>
            {
                _cancellationTokenSource.Cancel();

                var rabbitRepo = app.ApplicationServices.GetService<IRabbitRepo>();
                if (rabbitRepo != null)
                {
                    rabbitRepo.Shutdown().GetAwaiter().GetResult();
                }

                var rabbitListener = app.ApplicationServices.GetService<IRabbitListener>();
                if (rabbitListener != null)
                {
                    rabbitListener.Shutdown().GetAwaiter().GetResult();
                }

                var processorStateRabbitListener = app.ApplicationServices.GetService<IProcessorStateRabbitListner>();
                if (processorStateRabbitListener != null)
                {
                    processorStateRabbitListener.Shutdown().GetAwaiter().GetResult();
                }
            });
        }

    }
}
