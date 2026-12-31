using ShutdownAssistant.Bemfa;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Core.Security;
using ShutdownAssistant.Data;
using ShutdownAssistant.Data.Repositories;
using ShutdownAssistant.QQ;
using ShutdownAssistant.Service;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(options => options.ServiceName = "ShutdownAssistant");
builder.Services.AddHttpClient(nameof(QqAccessModule));

builder.Services.AddSingleton<AppDb>();
builder.Services.AddSingleton<PlanRepository>();
builder.Services.AddSingleton<PlanQuery>();
builder.Services.AddSingleton<DeviceRepository>();
builder.Services.AddSingleton<MemberRepository>();
builder.Services.AddSingleton<DedupRepository>();
builder.Services.AddSingleton<AuditRepository>();
builder.Services.AddSingleton<PlanStateMachine>();
builder.Services.AddSingleton<TotpVerifier>();
builder.Services.AddSingleton<PairingSession>();
builder.Services.AddSingleton<PendingInputSession>();
builder.Services.AddSingleton<SharedConsentGate>();
builder.Services.AddSingleton<IShutdownExecutor, ShutdownExecutor>();
builder.Services.AddSingleton<RequestHandler>();
builder.Services.AddSingleton<QqCommandProcessor>();
builder.Services.AddSingleton<BemfaCommandProcessor>();
builder.Services.AddSingleton<MaintenanceMode>();
builder.Services.AddSingleton<QqAccessModule>();
builder.Services.AddSingleton<BemfaAccessModule>();
builder.Services.AddHostedService<PlanScheduler>();
builder.Services.AddHostedService<PipeHostedService>();
builder.Services.AddHostedService<AccessModulesHostedService>();

var host = builder.Build();
host.Run();
