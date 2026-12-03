using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Services;
using VoiceTyper.Infrastructure;
using VoiceTyper.Infrastructure.Settings;

namespace VoiceTyper.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var store = new JsonSettingsStore();
        var options = store.Load();

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
        });

        builder.Services.AddSingleton<ISettingsStore>(store);
        builder.Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(options));
        builder.Services.AddVoiceTyperInfrastructure(options);
        builder.Services.AddSingleton<DictationService>();
        builder.Services.AddSingleton<TrayApplicationContext>();

        using var host = builder.Build();
        Application.Run(host.Services.GetRequiredService<TrayApplicationContext>());
    }
}
