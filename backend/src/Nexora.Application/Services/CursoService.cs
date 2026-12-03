using Nexora.Application.Abstractions;
using Nexora.Application.Dtos;
using Nexora.Domain.Common;
using Nexora.Domain.Entities;

namespace Nexora.Application.Services;

public class CursoService
{
    private readonly ICursoRepository _cursos;
    private readonly IUsuarioRepository _usuarios;
    private readonly IProcedimentosBanco _banco;
    private readonly IUnitOfWork _uow;

    public CursoService(ICursoRepository cursos, IUsuarioRepository usuarios, IProcedimentosBanco banco, IUnitOfWork uow)
    {
        _cursos = cursos;
        _usuarios = usuarios;
        _banco = banco;
        _uow = uow;
    }

    public Task<PaginaDto<CursoResumoDto>> CatalogoAsync(string? busca, string? categoria, int pagina, int tamanho, CancellationToken ct = default)
        => _banco.CatalogoAsync(busca, categoria, pagina, tamanho, ct);

    public async Task<IReadOnlyList<CategoriaDto>> CategoriasAsync(CancellationToken ct = default)
        => (await _cursos.ListarCategoriasAsync(ct)).Select(c => new CategoriaDto(c.Id, c.Nome)).ToList();

    /// <summary>
    /// Detalhe do curso. Rascunhos e arquivados só aparecem para o dono e o administrador.
    /// </summary>
    public async Task<CursoDetalheDto> ObterAsync(int id, int? usuarioId, PapelUsuario? papel, CancellationToken ct = default)
    {
        var curso = await _cursos.ObterComAulasAsync(id, ct) ?? throw new NaoEncontradoException("Curso não encontrado.");
        var podeVer = curso.Status == StatusCurso.Publicado
                      || papel == PapelUsuario.Administrador
                      || (usuarioId.HasValue && curso.PertenceA(usuarioId.Value));
        if (!podeVer) throw new NaoEncontradoException("Curso não encontrado.");
        return curso.ParaDetalheDto();
    }

    public async Task<IReadOnlyList<CursoDetalheDto>> MeusCursosComoProfessorAsync(int professorId, CancellationToken ct = default)
        => (await _cursos.ListarDoProfessorAsync(professorId, ct)).Select(c => c.ParaDetalheDto()).ToList();

    public async Task<CursoDetalheDto> CriarAsync(int usuarioId, CursoRequest req, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObterPorIdAsync(usuarioId, ct) ?? throw new NaoEncontradoException("Usuário não encontrado.");
        if (!usuario.PodeCriarCursos)
            throw new AcessoNegadoException("Apenas professores podem criar cursos.");

        var categoria = await _cursos.ObterOuCriarCategoriaAsync(req.Categoria, ct);
        var curso = new Curso(usuarioId, categoria.Id, req.Titulo, req.Descricao, req.Nivel ?? "Iniciante",
                              req.Preco, req.Miniatura ?? "default", req.CargaHoraria);
        curso.DefinirAulas(ConverterAulas(req.Aulas));
        if (req.Publicar) curso.Publicar();

        _cursos.Adicionar(curso);
        await _uow.SalvarAsync(usuarioId, ct);

        var salvo = await _cursos.ObterComAulasAsync(curso.Id, ct);
        return salvo!.ParaDetalheDto();
    }

    public async Task<CursoDetalheDto> AtualizarAsync(int cursoId, int usuarioId, PapelUsuario papel, CursoRequest req, CancellationToken ct = default)
    {
        var curso = await ObterParaEdicaoAsync(cursoId, usuarioId, papel, ct);
        var categoria = await _cursos.ObterOuCriarCategoriaAsync(req.Categoria, ct);

        // Aulas que vão sair do curso: o progresso delas é removido antes.
        var removidas = curso.Aulas.Where(a => a.Ordem > req.Aulas.Count).Select(a => a.Id).ToList();
        if (removidas.Count > 0)
            await _cursos.RemoverProgressoDasAulasAsync(removidas, ct);

        curso.AtualizarDados(categoria.Id, req.Titulo, req.Descricao, req.Nivel ?? curso.Nivel,
                             req.Preco, req.Miniatura ?? curso.Miniatura, req.CargaHoraria);
        curso.DefinirAulas(ConverterAulas(req.Aulas));
        if (req.Publicar) curso.Publicar(); else curso.VoltarParaRascunho();

        await _uow.SalvarAsync(usuarioId, ct);
        var salvo = await _cursos.ObterComAulasAsync(cursoId, ct);
        return salvo!.ParaDetalheDto();
    }

    /// <summary>
    /// Curso sem vendas é apagado. Curso com alunos é arquivado:
    /// sai do catálogo, mas quem comprou continua com acesso.
    /// </summary>
    public async Task<bool> RemoverAsync(int cursoId, int usuarioId, PapelUsuario papel, CancellationToken ct = default)
    {
        var curso = await ObterParaEdicaoAsync(cursoId, usuarioId, papel, ct);
        var arquivar = await _cursos.PossuiVendasOuAlunosAsync(cursoId, ct);
        if (arquivar) curso.Arquivar(); else _cursos.Remover(curso);
        await _uow.SalvarAsync(usuarioId, ct);
        return arquivar;
    }

    private async Task<Curso> ObterParaEdicaoAsync(int cursoId, int usuarioId, PapelUsuario papel, CancellationToken ct)
    {
        var curso = await _cursos.ObterComAulasAsync(cursoId, ct) ?? throw new NaoEncontradoException("Curso não encontrado.");
        if (papel != PapelUsuario.Administrador && !curso.PertenceA(usuarioId))
            throw new AcessoNegadoException("Você só pode alterar os seus próprios cursos.");
        return curso;
    }

    private static IEnumerable<(string, TipoAula, int)> ConverterAulas(IEnumerable<AulaRequest> aulas)
        => aulas.Select(a => (a.Titulo, Enum.Parse<TipoAula>(a.Tipo), a.DuracaoMin));
}
