using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nexora.Api.Middleware;
using Nexora.Application.Dtos;
using Nexora.Application.Services;

namespace Nexora.Api.Controllers;

/// <summary>Login e cadastro. Devolve o token JWT usado nas demais rotas.</summary>
[ApiController]
[Route("api/auth")]
[EnableRateLimiting("login")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    public AuthController(AuthService auth) => _auth = auth;

    /// <summary>Entra com e-mail e senha.</summary>
    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req, CancellationToken ct)
        => Ok(await _auth.LoginAsync(req, ct));

    /// <summary>Cria uma conta de aluno ou de professor.</summary>
    [HttpPost("registrar")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthResponse>> Registrar(RegistroRequest req, CancellationToken ct)
    {
        var resposta = await _auth.RegistrarAsync(req, ct);
        return CreatedAtAction(nameof(UsuariosController.Eu), "Usuarios", null, resposta);
    }
}

/// <summary>Perfil do usuário logado.</summary>
[ApiController]
[Route("api/usuarios")]
[Authorize]
public class UsuariosController : ControllerBase
{
    private readonly UsuarioService _usuarios;
    public UsuariosController(UsuarioService usuarios) => _usuarios = usuarios;

    [HttpGet("me")]
    public async Task<ActionResult<UsuarioDto>> Eu(CancellationToken ct)
        => Ok(await _usuarios.ObterAsync(User.UsuarioId(), ct));

    [HttpPut("me")]
    public async Task<ActionResult<UsuarioDto>> AtualizarPerfil(AtualizarPerfilRequest req, CancellationToken ct)
        => Ok(await _usuarios.AtualizarPerfilAsync(User.UsuarioId(), req, ct));

    /// <summary>Baixa todos os dados pessoais do usuário logado (LGPD, art. 18).</summary>
    [HttpGet("me/dados")]
    public async Task<ActionResult<DadosPessoaisDto>> MeusDados(CancellationToken ct)
        => Ok(await _usuarios.ExportarDadosAsync(User.UsuarioId(), ct));

    /// <summary>Exclui a conta: os dados pessoais são anonimizados e o acesso é bloqueado (LGPD, art. 18).</summary>
    [HttpDelete("me")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ExcluirConta(CancellationToken ct)
    {
        await _usuarios.ExcluirContaAsync(User.UsuarioId(), ct);
        return NoContent();
    }
}

/// <summary>Área administrativa: contas, relatórios e auditoria.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = "Administrador")]
public class AdminController : ControllerBase
{
    private readonly UsuarioService _usuarios;
    private readonly DashboardService _dashboard;

    public AdminController(UsuarioService usuarios, DashboardService dashboard)
    {
        _usuarios = usuarios;
        _dashboard = dashboard;
    }

    [HttpGet("usuarios")]
    public async Task<ActionResult<IReadOnlyList<UsuarioDto>>> Usuarios(string? busca, int pagina = 1, int tamanho = 50, CancellationToken ct = default)
        => Ok(await _usuarios.ListarAsync(busca, pagina, tamanho, ct));

    /// <summary>Bloqueia ou reativa uma conta.</summary>
    [HttpPatch("usuarios/{id:int}/status")]
    public async Task<ActionResult<UsuarioDto>> AlterarStatus(int id, AlterarStatusUsuarioRequest req, CancellationToken ct)
        => Ok(await _usuarios.AlterarStatusAsync(User.UsuarioId(), id, req.Ativo, ct));

    /// <summary>Vendas e receita por mês e categoria (procedure sp_RelatorioReceitaMensal).</summary>
    [HttpGet("relatorios/receita")]
    public async Task<ActionResult<IReadOnlyList<ReceitaMensalDto>>> Receita(int? ano, CancellationToken ct)
        => Ok(await _dashboard.ReceitaMensalAsync(ano ?? DateTime.UtcNow.Year, ct));

    /// <summary>Trilha de auditoria gravada pelos triggers.</summary>
    [HttpGet("auditoria")]
    public async Task<ActionResult<IReadOnlyList<LogAuditoriaDto>>> Auditoria(int pagina = 1, int tamanho = 50, CancellationToken ct = default)
        => Ok(await _dashboard.AuditoriaAsync(pagina, tamanho, ct));
}
