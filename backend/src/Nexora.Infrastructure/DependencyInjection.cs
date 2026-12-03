using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexora.Application.Abstractions;
using Nexora.Infrastructure.Data;
using Nexora.Infrastructure.Repositories;
using Nexora.Infrastructure.Security;

namespace Nexora.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfraestrutura(this IServiceCollection services, IConfiguration config)
    {
        var conexao = config.GetConnectionString("Nexora")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:Nexora.");

        services.AddDbContext<NexoraDbContext>(o => o.UseSqlServer(conexao, sql =>
        {
            sql.EnableRetryOnFailure(maxRetryCount: 5);          // nuvem: tolera falhas passageiras
            sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
        }));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<NexoraDbContext>());
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<ICursoRepository, CursoRepository>();
        services.AddScoped<IMatriculaRepository, MatriculaRepository>();
        services.AddScoped<IProcedimentosBanco, ProcedimentosBanco>();

        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Secao));
        services.AddSingleton<ISenhaHasher, Pbkdf2SenhaHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        return services;
    }
}
