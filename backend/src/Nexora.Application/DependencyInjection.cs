using Microsoft.Extensions.DependencyInjection;
using Nexora.Application.Services;

namespace Nexora.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAplicacao(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<CursoService>();
        services.AddScoped<MatriculaService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<UsuarioService>();
        services.AddScoped<SyncService>();
        return services;
    }
}
