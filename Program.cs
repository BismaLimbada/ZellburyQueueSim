using ZellburyQueueSim.Components;
using ZellburyQueueSim.Services;

if (args.Contains("--selftest"))
    return SelfTest.Run();

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddSingleton<ZellburyDataService>();
builder.Services.AddScoped<SimulationService>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}
app.UseStaticFiles();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
return 0;
