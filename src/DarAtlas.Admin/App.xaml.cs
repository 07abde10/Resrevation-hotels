using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using Serilog;

namespace DarAtlas.Admin;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var french = new CultureInfo("fr-FR");
        CultureInfo.DefaultThreadCurrentCulture = french;
        CultureInfo.DefaultThreadCurrentUICulture = french;
        Thread.CurrentThread.CurrentCulture = french;
        Thread.CurrentThread.CurrentUICulture = french;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(french.IetfLanguageTag)));

        AppPaths.Ensure();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(Path.Combine(AppPaths.LogsDir, "admin-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30)
            .CreateLogger();
        Log.Information("Back-office démarré. Données : {Root}", AppPaths.DataRoot);

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Erreur non gérée dans l'interface");
            Ui.Error("Une erreur inattendue s'est produite :\n\n" + args.Exception.Message + "\n\nElle a été enregistrée dans le journal.");
            args.Handled = true;
        };

        AppServices.Load();

        try
        {
            using var db = AppDbContext.CreateDefault();
            DbInitializer.Initialize(db);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Impossible d'ouvrir la base de données");
            Ui.Error($"Impossible d'ouvrir la base de données ({AppPaths.DatabaseFile}) :\n{ex.Message}");
            Shutdown(1);
            return;
        }

        new LoginWindow().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("Back-office fermé");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
