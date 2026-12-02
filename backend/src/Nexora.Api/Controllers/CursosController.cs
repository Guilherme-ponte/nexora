using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nexora.Api.Middleware;
using Nexora.Application.Dtos;
using Nexora.Application.Services;

namespace Nexora.Api.Controllers;

/// <summary>Catálogo e gestão de cursos.</summary>
[ApiController]
[Route("api/cursos")]
public class CursosController : ControllerBase
{
    private readonly CursoService _cursos;
    public CursosController(CursoService cursos) => _cursos = cursos;

    /// <summary>Catálogo público com busca, filtro por categoria e paginação.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PaginaDto<CursoResumoDto>>> Catalogo(
        string? busca, string? categoria, int pagina = 1, int tamanho = 20, CancellationToken ct = default)
        => Ok(await _cursos.CatalogoAsync(busca, categoria, pagina, tamanho, ct));

    /// <summary>Detalhe do curso com a lista de aulas.</summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<CursoDetalheDto>> Obter(int id, CancellationToken ct)
        => Ok(await _cursos.ObterAsync(id, User.UsuarioIdOuNulo(), User.PapelOuNulo(), ct));

    [HttpGet("/api/categorias")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<CategoriaDto>>> Categorias(CancellationToken ct)
        => Ok(await _cursos.CategoriasAsync(ct));

    /// <summary>Cursos do professor logado, inclusive rascunhos.</summary>
    [HttpGet("meus")]
    [Authorize(Policy = "Professor")]
    public async Task<ActionResult<IReadOnlyList<CursoDetalheDto>>> Meus(CancellationToken ct)
        => Ok(await _cursos.MeusCursosComoProfessorAsync(User.UsuarioId(), ct));

    [HttpPost]
    [Authorize(Policy = "Professor")]
    [ProducesResponseType<CursoDetalheDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CursoDetalheDto>> Criar(CursoRequest req, CancellationToken ct)
    {
        var curso = await _cursos.CriarAsync(User.UsuarioId(), req, ct);
        return CreatedAtAction(nameof(Obter), new { id = curso.Id }, curso);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = "Professor")]
    public async Task<ActionResult<CursoDetalheDto>> Atualizar(int id, CursoRequest req, CancellationToken ct)
        => Ok(await _cursos.AtualizarAsync(id, User.UsuarioId(), User.Papel(), req, ct));

    /// <summary>Apaga o curso, ou arquiva se ele já tiver alunos.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "Professor")]
    public async Task<IActionResult> Remover(int id, CancellationToken ct)
    {
        var arquivado = await _cursos.RemoverAsync(id, User.UsuarioId(), User.Papel(), ct);
        return Ok(new { arquivado });
    }
}
