using Microsoft.Extensions.Logging;
using Nexora.Mobile.Services;
using Nexora.Mobile.ViewModels;
using Nexora.Mobile.Views;

namespace Nexora.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Serviços (uma instância para o app inteiro)
        builder.Services.AddSingleton<SessaoService>();
        builder.Services.AddSingleton<ApiClient>();
        builder.Services.AddSingleton<BancoLocal>();
        builder.Services.AddSingleton<SyncService>();
        builder.Services.AddSingleton<AppShell>();

        // Telas e ViewModels (MVVM)
        builder.Services.AddTransient<LoginPage>().AddTransient<LoginViewModel>();
        builder.Services.AddTransient<CatalogoPage>().AddTransient<CatalogoViewModel>();
        builder.Services.AddTransient<CursoPage>().AddTransient<CursoViewModel>();
        builder.Services.AddTransient<MeusCursosPage>().AddTransient<MeusCursosViewModel>();
        builder.Services.AddTransient<AulaPage>().AddTransient<AulaViewModel>();
        builder.Services.AddTransient<PerfilPage>().AddTransient<PerfilViewModel>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
