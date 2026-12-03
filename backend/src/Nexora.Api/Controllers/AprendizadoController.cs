using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexora.Api.Middleware;
using Nexora.Application.Dtos;
using Nexora.Application.Services;

namespace Nexora.Api.Controllers;

/// <summary>Compra, matrícula, progresso e certificados do aluno.</summary>
[ApiController]
[Route("api")]
public class AprendizadoController : ControllerBase
{
    private readonly MatriculaService _matriculas;
    public AprendizadoController(MatriculaService matriculas) => _matriculas = matriculas;

    /// <summary>Compra o curso e matricula o aluno (procedure sp_MatricularAluno).</summary>
    [HttpPost("matriculas")]
    [Authorize(Policy = "Aluno")]
    [ProducesResponseType<MatriculaDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<MatriculaDto>> Matricular(MatricularRequest req, CancellationToken ct)
    {
        var matricula = await _matriculas.MatricularAsync(User.UsuarioId(), req, ct);
        return Created($"/api/matriculas/{matricula.Id}", matricula);
    }

    [HttpGet("matriculas/minhas")]
    [Authorize(Policy = "Aluno")]
    public async Task<ActionResult<IReadOnlyList<MatriculaDetalheDto>>> Minhas(CancellationToken ct)
        => Ok(await _matriculas.MinhasAsync(User.UsuarioId(), ct));

    /// <summary>Marca uma aula como concluída e devolve o novo progresso.</summary>
    [HttpPost("progresso")]
    [Authorize(Policy = "Aluno")]
    public async Task<ActionResult<ProgressoDto>> ConcluirAula(ConcluirAulaRequest req, CancellationToken ct)
        => Ok(await _matriculas.ConcluirAulaAsync(User.UsuarioId(), req, ct));

    [HttpGet("progresso/{cursoId:int}")]
    [Authorize(Policy = "Aluno")]
    public async Task<ActionResult<IReadOnlyList<int>>> AulasConcluidas(int cursoId, CancellationToken ct)
        => Ok(await _matriculas.AulasConcluidasAsync(User.UsuarioId(), cursoId, ct));

    [HttpGet("certificados/{matriculaId:int}")]
    [Authorize(Policy = "Aluno")]
    public async Task<ActionResult<CertificadoDto>> Certificado(int matriculaId, CancellationToken ct)
        => Ok(await _matriculas.CertificadoAsync(User.UsuarioId(), matriculaId, ct));

    /// <summary>Validação pública de um certificado pelo código.</summary>
    [HttpGet("certificados/validar/{codigo}")]
    [AllowAnonymous]
    public async Task<ActionResult<CertificadoDto>> Validar(string codigo, CancellationToken ct)
        => Ok(await _matriculas.ValidarCertificadoAsync(codigo, ct));
}

/// <summary>Painel do professor.</summary>
[ApiController]
[Route("api/professor")]
[Authorize(Policy = "Professor")]
public class ProfessorController : ControllerBase
{
    private readonly DashboardService _dashboard;
    public ProfessorController(DashboardService dashboard) => _dashboard = dashboard;

    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardProfessorDto>> Dashboard(CancellationToken ct)
        => Ok(await _dashboard.ProfessorAsync(User.UsuarioId(), ct));

    [HttpGet("alunos")]
    public async Task<ActionResult<IReadOnlyList<AlunoDoProfessorDto>>> Alunos(CancellationToken ct)
        => Ok(await _dashboard.AlunosAsync(User.UsuarioId(), ct));
}

/// <summary>
/// Sincronização do site e do app mobile. O app guarda os dados no
/// aparelho (SQLite) e chama estas rotas quando volta a ter internet.
/// </summary>
[ApiController]
[Route("api/sync")]
[Authorize]
public class SyncController : ControllerBase
{
    private readonly SyncService _sync;
    private readonly MatriculaService _matriculas;

    public SyncController(SyncService sync, MatriculaService matriculas)
    {
        _sync = sync;
        _matriculas = matriculas;
    }

    /// <summary>Tudo o que mudou desde a data informada (ou tudo, na primeira vez).</summary>
    [HttpGet]
    public async Task<ActionResult<SyncResponse>> Baixar(DateTime? desde, CancellationToken ct)
        => Ok(await _sync.SincronizarAsync(User.UsuarioId(), User.Papel(), desde?.ToUniversalTime(), ct));

    /// <summary>Envia as aulas concluídas sem internet.</summary>
    [HttpPost("progresso")]
    [Authorize(Policy = "Aluno")]
    public async Task<ActionResult<IReadOnlyList<SyncProgressoItemResultado>>> EnviarProgresso(SyncProgressoRequest req, CancellationToken ct)
        => Ok(await _matriculas.SincronizarProgressoAsync(User.UsuarioId(), req, ct));
}
