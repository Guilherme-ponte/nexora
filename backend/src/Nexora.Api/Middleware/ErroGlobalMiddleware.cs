using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexora.Domain.Common;

namespace Nexora.Api.Middleware;

/// <summary>
/// Converte as exceções em respostas HTTP padronizadas (RFC 7807,
/// "problem details"), sem expor detalhes internos ao cliente.
/// </summary>
public class ErroGlobalMiddleware
{
    private readonly RequestDelegate _proximo;
    private readonly ILogger<ErroGlobalMiddleware> _log;

    public ErroGlobalMiddleware(RequestDelegate proximo, ILogger<ErroGlobalMiddleware> log)
    {
        _proximo = proximo;
        _log = log;
    }

    public async Task InvokeAsync(HttpContext contexto)
    {
        try
        {
            await _proximo(contexto);
        }
        catch (Exception ex)
        {
            var (status, titulo) = ex switch
            {
                DomainException => (StatusCodes.Status400BadRequest, ex.Message),
                NaoEncontradoException => (StatusCodes.Status404NotFound, ex.Message),
                AcessoNegadoException => (StatusCodes.Status403Forbidden, ex.Message),
                DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "O registro foi alterado por outra pessoa. Recarregue e tente de novo."),
                OperationCanceledException => (499, "Requisição cancelada."),
                _ => (StatusCodes.Status500InternalServerError, "Ocorreu um erro inesperado. Tente novamente.")
            };

            if (status >= 500)
                _log.LogError(ex, "Erro não tratado em {Metodo} {Caminho}", contexto.Request.Method, contexto.Request.Path);
            else
                _log.LogInformation("Regra de negócio: {Mensagem}", ex.Message);

            if (contexto.Response.HasStarted) throw;

            contexto.Response.StatusCode = status;
            await contexto.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = titulo,
                Instance = contexto.Request.Path
            });
        }
    }
}

public static class ClaimsPrincipalExtensions
{
    /// <summary>Id do usuário logado (claim "sub" do token).</summary>
    public static int UsuarioId(this ClaimsPrincipal user)
    {
        var valor = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return int.TryParse(valor, out var id) ? id : throw new AcessoNegadoException("Sessão inválida. Entre novamente.");
    }

    public static int? UsuarioIdOuNulo(this ClaimsPrincipal user)
        => user.Identity?.IsAuthenticated == true ? user.UsuarioId() : null;

    public static PapelUsuario Papel(this ClaimsPrincipal user)
        => Enum.TryParse<PapelUsuario>(user.FindFirstValue(ClaimTypes.Role) ?? user.FindFirstValue("role"), out var p)
            ? p
            : PapelUsuario.Aluno;

    public static PapelUsuario? PapelOuNulo(this ClaimsPrincipal user)
        => user.Identity?.IsAuthenticated == true ? user.Papel() : null;
}
