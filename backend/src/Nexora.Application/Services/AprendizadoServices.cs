using Nexora.Application.Abstractions;
using Nexora.Application.Dtos;
using Nexora.Domain.Common;

namespace Nexora.Application.Services;

/// <summary>Matrícula, progresso nas aulas e certificados do aluno.</summary>
public class MatriculaService
{
    private readonly IMatriculaRepository _matriculas;
    private readonly IProcedimentosBanco _banco;

    public MatriculaService(IMatriculaRepository matriculas, IProcedimentosBanco banco)
    {
        _matriculas = matriculas;
        _banco = banco;
    }

    public Task<MatriculaDto> MatricularAsync(int alunoId, MatricularRequest req, CancellationToken ct = default)
        => _banco.MatricularAsync(alunoId, req.CursoId, req.Metodo, ct);

    public async Task<IReadOnlyList<MatriculaDetalheDto>> MinhasAsync(int alunoId, CancellationToken ct = default)
        => (await _matriculas.ListarDoAlunoAsync(alunoId, null, ct)).Select(m => m.ParaDto()).ToList();

    public Task<ProgressoDto> ConcluirAulaAsync(int alunoId, ConcluirAulaRequest req, CancellationToken ct = default)
        => _banco.ConcluirAulaAsync(alunoId, req.AulaId, req.ConcluidaEm, ct);

    public Task<IReadOnlyList<int>> AulasConcluidasAsync(int alunoId, int cursoId, CancellationToken ct = default)
        => _matriculas.AulasConcluidasAsync(alunoId, cursoId, ct);

    public async Task<CertificadoDto> CertificadoAsync(int alunoId, int matriculaId, CancellationToken ct = default)
    {
        var matricula = await _matriculas.ObterAsync(matriculaId, ct) ?? throw new NaoEncontradoException("Matrícula não encontrada.");
        if (matricula.AlunoId != alunoId) throw new AcessoNegadoException("Este certificado é de outro aluno.");
        return await _banco.EmitirCertificadoAsync(matriculaId, ct);
    }

    public async Task<CertificadoDto> ValidarCertificadoAsync(string codigo, CancellationToken ct = default)
        => await _banco.ValidarCertificadoAsync(codigo.Trim().ToUpperInvariant(), ct)
           ?? throw new NaoEncontradoException("Certificado não encontrado.");

    /// <summary>
    /// Recebe as aulas concluídas pelo app enquanto estava sem internet.
    /// Cada item é processado separadamente: um erro não impede os outros.
    /// </summary>
    public async Task<IReadOnlyList<SyncProgressoItemResultado>> SincronizarProgressoAsync(
        int alunoId, SyncProgressoRequest req, CancellationToken ct = default)
    {
        var resultados = new List<SyncProgressoItemResultado>();
        foreach (var item in req.Itens.DistinctBy(i => i.AulaId))
        {
            try
            {
                var progresso = await _banco.ConcluirAulaAsync(alunoId, item.AulaId, item.ConcluidaEm, ct);
                resultados.Add(new(item.AulaId, true, null, progresso));
            }
            catch (DomainException ex)
            {
                resultados.Add(new(item.AulaId, false, ex.Message, null));
            }
            catch (NaoEncontradoException ex)
            {
                resultados.Add(new(item.AulaId, false, ex.Message, null));
            }
        }
        return resultados;
    }
}

/// <summary>Painel do professor e relatórios do administrador.</summary>
public class DashboardService
{
    /// <summary>Percentual do valor da venda repassado ao professor (parâmetro de negócio).</summary>
    public const decimal PercentualRepassePadrao = 70m;

    private readonly IProcedimentosBanco _banco;

    public DashboardService(IProcedimentosBanco banco) => _banco = banco;

    public async Task<DashboardProfessorDto> ProfessorAsync(int professorId, CancellationToken ct = default)
    {
        var cursos = await _banco.DashboardProfessorAsync(professorId, PercentualRepassePadrao, ct);
        var alunos = await _banco.AlunosDoProfessorAsync(professorId, ct);
        return new DashboardProfessorDto(
            TotalCursos: cursos.Count,
            TotalAlunos: alunos.Select(a => a.AlunoId).Distinct().Count(),
            ReceitaBruta: cursos.Sum(c => c.ReceitaBruta),
            Repasse: cursos.Sum(c => c.Repasse),
            Cursos: cursos);
    }

    public Task<IReadOnlyList<AlunoDoProfessorDto>> AlunosAsync(int professorId, CancellationToken ct = default)
        => _banco.AlunosDoProfessorAsync(professorId, ct);

    public Task<IReadOnlyList<ReceitaMensalDto>> ReceitaMensalAsync(int ano, CancellationToken ct = default)
        => _banco.RelatorioReceitaAsync(ano, ct);

    public Task<IReadOnlyList<LogAuditoriaDto>> AuditoriaAsync(int pagina, int tamanho, CancellationToken ct = default)
        => _banco.AuditoriaAsync(Math.Max(1, pagina), Math.Clamp(tamanho, 1, 200), ct);
}

/// <summary>Perfil do usuário e administração de contas.</summary>
public class UsuarioService
{
    private readonly IUsuarioRepository _usuarios;
    private readonly IMatriculaRepository _matriculas;
    private readonly ISenhaHasher _hasher;
    private readonly IUnitOfWork _uow;

    public UsuarioService(IUsuarioRepository usuarios, IMatriculaRepository matriculas, ISenhaHasher hasher, IUnitOfWork uow)
    {
        _usuarios = usuarios;
        _matriculas = matriculas;
        _hasher = hasher;
        _uow = uow;
    }

    /// <summary>Portabilidade e acesso (LGPD, art. 18, II e V): todos os dados do titular em JSON.</summary>
    public async Task<DadosPessoaisDto> ExportarDadosAsync(int id, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObterPorIdAsync(id, ct) ?? throw new NaoEncontradoException("Usuário não encontrado.");
        var matriculas = (await _matriculas.ListarDoAlunoAsync(id, null, ct)).Select(m => m.ParaDto()).ToList();
        var pagamentos = (await _matriculas.ListarPagamentosAsync(id, ct))
            .Select(p => new PagamentoDto(p.Id, p.CursoId, p.Valor, p.Metodo.ToString(), p.Status.ToString(), p.CriadoEm, p.AprovadoEm))
            .ToList();
        return new DadosPessoaisDto(usuario.ParaDto(), matriculas, pagamentos, DateTime.UtcNow);
    }

    /// <summary>
    /// Eliminação (LGPD, art. 18, VI): anonimiza a conta. O token atual deixa de
    /// valer na próxima requisição, porque a conta fica inativa.
    /// </summary>
    public async Task ExcluirContaAsync(int id, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObterPorIdAsync(id, ct) ?? throw new NaoEncontradoException("Usuário não encontrado.");
        usuario.Anonimizar(_hasher.GerarHash(Guid.NewGuid().ToString("N")));
        await _uow.SalvarAsync(id, ct);
    }

    public async Task<UsuarioDto> ObterAsync(int id, CancellationToken ct = default)
        => (await _usuarios.ObterPorIdAsync(id, ct) ?? throw new NaoEncontradoException("Usuário não encontrado.")).ParaDto();

    public async Task<UsuarioDto> AtualizarPerfilAsync(int id, AtualizarPerfilRequest req, CancellationToken ct = default)
    {
        var usuario = await _usuarios.ObterPorIdAsync(id, ct) ?? throw new NaoEncontradoException("Usuário não encontrado.");
        usuario.AtualizarPerfil(req.Nome, req.Bio);
        await _uow.SalvarAsync(id, ct);
        return usuario.ParaDto();
    }

    public async Task<IReadOnlyList<UsuarioDto>> ListarAsync(string? busca, int pagina, int tamanho, CancellationToken ct = default)
        => (await _usuarios.ListarAsync(busca, Math.Max(1, pagina), Math.Clamp(tamanho, 1, 100), ct)).Select(u => u.ParaDto()).ToList();

    public async Task<UsuarioDto> AlterarStatusAsync(int adminId, int usuarioId, bool ativo, CancellationToken ct = default)
    {
        if (adminId == usuarioId) throw new DomainException("Você não pode bloquear a sua própria conta.");
        var usuario = await _usuarios.ObterPorIdAsync(usuarioId, ct) ?? throw new NaoEncontradoException("Usuário não encontrado.");
        if (ativo) usuario.Reativar(); else usuario.Bloquear();
        await _uow.SalvarAsync(adminId, ct);
        return usuario.ParaDto();
    }
}

/// <summary>
/// Sincronização usada pelo site e pelo app mobile: devolve só o que
/// mudou desde a última sincronização (parâmetro "desde").
/// </summary>
public class SyncService
{
    private readonly ICursoRepository _cursos;
    private readonly IMatriculaRepository _matriculas;
    private readonly IUsuarioRepository _usuarios;

    public SyncService(ICursoRepository cursos, IMatriculaRepository matriculas, IUsuarioRepository usuarios)
    {
        _cursos = cursos;
        _matriculas = matriculas;
        _usuarios = usuarios;
    }

    public async Task<SyncResponse> SincronizarAsync(int usuarioId, PapelUsuario papel, DateTime? desde, CancellationToken ct = default)
    {
        var agora = DateTime.UtcNow;

        var matriculas = papel == PapelUsuario.Aluno
            ? await _matriculas.ListarDoAlunoAsync(usuarioId, null, ct)
            : Array.Empty<Domain.Entities.Matricula>();

        var cursos = await _cursos.ListarAlteradosDesdeAsync(
            desde,
            papel == PapelUsuario.Professor ? usuarioId : null,
            matriculas.Select(m => m.CursoId),
            ct);

        var concluidas = papel == PapelUsuario.Aluno
            ? (await _matriculas.TodasAulasConcluidasAsync(usuarioId, ct)).Select(x => new AulaConcluidaDto(x.CursoId, x.AulaId)).ToList()
            : new List<AulaConcluidaDto>();

        var professores = await _usuarios.ListarProfessoresAsync(cursos.Select(c => c.ProfessorId).Distinct(), ct);

        return new SyncResponse(
            agora,
            cursos.Select(c => c.ParaDetalheDto()).ToList(),
            matriculas.Where(m => desde is null || m.AtualizadoEm >= desde).Select(m => m.ParaDto()).ToList(),
            concluidas,
            professores.Select(p => p.ParaDto()).ToList());
    }
}
