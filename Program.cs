using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using ZellburyQueueSim.Components;
using ZellburyQueueSim.Services;

if (args.Contains("--selftest"))
    return SelfTest.Run();

// One-click launcher mode: when the app is started as the published .exe (that is, not through the Development profile of
// "dotnet run") it runs from its own folder, picks a free local port by itself and opens the browser.
bool launcher = !string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase)
                && Environment.GetEnvironmentVariable("ASPNETCORE_URLS") is null
                && !args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase));

var builder = launcher
    ? WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory })
    : WebApplication.CreateBuilder(args);
if (launcher) builder.WebHost.UseUrls(FindFreeUrl());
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

if (launcher)
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var url = app.Urls.FirstOrDefault() ?? "http://localhost:5133";
        Console.WriteLine();
        Console.WriteLine("  Zellbury Queue Simulator is running at " + url);
        Console.WriteLine("  Your browser opens automatically. Close this window to stop the simulator.");
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { Console.WriteLine("  Could not open the browser by itself; open this address manually: " + url); }
    });
}

app.Run();
return 0;

// first free port from 5133 on (falls back to the next ones when it is busy)
static string FindFreeUrl()
{
    for (int port = 5133; port < 5233; port++)
    {
        try
        {
            var probe = new TcpListener(IPAddress.Loopback, port);
            probe.Start();
            probe.Stop();
            return $"http://localhost:{port}";
        }
        catch (SocketException) { }
    }
    return "http://localhost:5133";
}
