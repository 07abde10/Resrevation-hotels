using System.Globalization;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;

AppPaths.Ensure();

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(Path.Combine(AppPaths.LogsDir, "web-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    builder.Services.AddControllersWithViews();
    builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(AppPaths.ConnectionString,
        s => s.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

    var smtp = builder.Configuration.GetSection("Smtp").Get<EmailSettings>() ?? new EmailSettings();
    builder.Services.AddSingleton(smtp);
    builder.Services.AddSingleton<EmailService>();

    builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(o =>
        {
            o.LoginPath = "/compte/connexion";
            o.AccessDeniedPath = "/compte/connexion";
            o.Cookie.Name = "daratlas.auth";
            o.ExpireTimeSpan = TimeSpan.FromDays(14);
            o.SlidingExpiration = true;
        });

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        DbInitializer.Initialize(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    var french = new CultureInfo("fr-FR");
    app.UseRequestLocalization(new RequestLocalizationOptions
    {
        DefaultRequestCulture = new RequestCulture(french),
        SupportedCultures = new[] { french },
        SupportedUICultures = new[] { french }
    });

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/erreur");
        app.UseHsts();
    }
    app.UseStatusCodePagesWithReExecute("/erreur", "?code={0}");

    app.UseSerilogRequestLogging();
    app.UseStaticFiles();
    app.UseRouting();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    Log.Information("Front-office Dar Atlas démarré. Données : {Root}", AppPaths.DataRoot);
    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Le front-office s'est arrêté sur une erreur");
}
finally
{
    Log.CloseAndFlush();
}
