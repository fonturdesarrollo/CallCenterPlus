using CallCenterPlus.Authorization;
using CallCenterPlus.Core;
using CallCenterPlus.Core.Data;
using CallCenterPlus.Hubs;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var mvcBuilder = builder.Services.AddControllersWithViews(options =>
{
	options.Filters.Add<ActiveAgentFilter>();
	options.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(
		value => "Este campo es requerido.");
	options.ModelBindingMessageProvider.SetMissingKeyOrValueAccessor(
		() => "Este campo es requerido.");
	options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(
		value => "Este valor no es válido.");
	options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor(
		(value, field) => $"El valor '{value}' no es válido.");
});
if (builder.Environment.IsDevelopment())
{
	mvcBuilder.AddRazorRuntimeCompilation();
}
builder.Services.AddScoped<ISqlConnectionFactory, SqlConnectionFactory>();
builder.Services.AddScoped<IEmployees, Employees>();
builder.Services.AddScoped<IServiceAreas, ServiceAreas>();
builder.Services.AddScoped<ITickets, Tickets>();
builder.Services.AddScoped<IGeography, Geography>();
builder.Services.AddScoped<ISecurity, Security>();
builder.Services.AddScoped<IWorkSchedules, WorkSchedules>();
builder.Services.AddScoped<ClientInfoService>();
builder.Services.Configure<ReCaptchaOptions>(builder.Configuration.GetSection(ReCaptchaOptions.SectionName));
builder.Services.Configure<MaintenanceOptions>(builder.Configuration.GetSection(MaintenanceOptions.SectionName));
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<IReCaptchaVerifier, ReCaptchaVerifier>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddSingleton<EmployeeLoginAttempts>();
builder.Services.AddSingleton<AgentLoginAttempts>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR();

builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection(TelegramOptions.SectionName));
builder.Services.AddHttpClient(TelegramTicketNotifier.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddSingleton<TelegramTicketNotifier>();
builder.Services.AddSingleton<ITicketNotifier>(sp => sp.GetRequiredService<TelegramTicketNotifier>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<TelegramTicketNotifier>());

builder.Services.AddDataProtection()
	.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
	options.IdleTimeout = TimeSpan.FromMinutes(30);
	options.Cookie.HttpOnly = true;
	options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
	app.UseExceptionHandler("/Home/Error");
}
// Before UseRouting: while active, it rewrites every request to the maintenance view.
app.UseMiddleware<MaintenanceMiddleware>();

app.UseRouting();

app.UseSession();

app.UseAuthorization();

app.UseStaticFiles();

app.MapControllerRoute(
	name: "default",
	pattern: "{controller=Account}/{action=Login}/{id?}");

app.MapHub<TicketsHub>("/hubs/tickets");


app.Run();
