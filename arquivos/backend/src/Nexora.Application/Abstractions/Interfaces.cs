using Nexora.Application.Dtos;
using Nexora.Domain.Entities;

namespace Nexora.Application.Abstractions;

/* Interfaces da camada de aplicação. A camada de infraestrutura
   implementa cada uma (inversão de dependência): a aplicação não
   conhece o Entity Framework nem o SQL Server. */

public interface IUsuarioRepository
{
    Task<Usuario?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct = default);
    Task<bool> EmailExisteAsync(string email, CancellationToken ct = default);
    /// <summary>Consulta leve usada a cada requisição autenticada (revogação do token de conta bloqueada).</summary>
    Task<bool> EstaAtivoAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Usuario>> ListarAsync(string? busca, int pagina, int tamanho, CancellationToken ct = default);
    Task<IReadOnlyList<Professor>> ListarProfessoresAsync(IEnumerable<int> ids, CancellationToken ct = default);
    void Adicionar(Usuario usuario);
}

public interface ICursoRepository
{
    Task<Curso?> ObterComAulasAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Curso>> ListarDoProfessorAsync(int professorId, CancellationToken ct = default);
    Task<IReadOnlyList<Curso>> ListarAlteradosDesdeAsync(DateTime? desde, int? professorId, IEnumerable<int> cursosDoAluno, CancellationToken ct = default);
    Task<Categoria> ObterOuCriarCategoriaAsync(string nome, CancellationToken ct = default);
    Task<IReadOnlyList<Categoria>> ListarCategoriasAsync(CancellationToken ct = default);
    Task<bool> PossuiVendasOuAlunosAsync(int cursoId, CancellationToken ct = default);
    Task RemoverProgressoDasAulasAsync(IEnumerable<int> aulaIds, CancellationToken ct = default);
    void Adicionar(Curso curso);
    void Remover(Curso curso);
}

public interface IMatriculaRepository
{
    Task<IReadOnlyList<Matricula>> ListarDoAlunoAsync(int alunoId, DateTime? desde = null, CancellationToken ct = default);
    Task<Matricula?> ObterAsync(int matriculaId, CancellationToken ct = default);
    Task<IReadOnlyList<int>> AulasConcluidasAsync(int alunoId, int cursoId, CancellationToken ct = default);
    Task<IReadOnlyList<(int CursoId, int AulaId)>> TodasAulasConcluidasAsync(int alunoId, CancellationToken ct = default);
    Task<IReadOnlyList<Pagamento>> ListarPagamentosAsync(int alunoId, CancellationToken ct = default);
}

/// <summary>Chamadas às procedures do banco (regras que vivem no SQL Server).</summary>
public interface IProcedimentosBanco
{
    Task<PaginaDto<CursoResumoDto>> CatalogoAsync(string? busca, string? categoria, int pagina, int tamanho, CancellationToken ct = default);
    Task<MatriculaDto> MatricularAsync(int alunoId, int cursoId, string metodo, CancellationToken ct = default);
    Task<ProgressoDto> ConcluirAulaAsync(int alunoId, int aulaId, DateTime? concluidaEm, CancellationToken ct = default);
    Task<CertificadoDto> EmitirCertificadoAsync(int matriculaId, CancellationToken ct = default);
    Task<IReadOnlyList<CursoDashboardDto>> DashboardProfessorAsync(int professorId, decimal percentualRepasse, CancellationToken ct = default);
    Task<IReadOnlyList<AlunoDoProfessorDto>> AlunosDoProfessorAsync(int professorId, CancellationToken ct = default);
    Task<IReadOnlyList<ReceitaMensalDto>> RelatorioReceitaAsync(int ano, CancellationToken ct = default);
    Task<IReadOnlyList<LogAuditoriaDto>> AuditoriaAsync(int pagina, int tamanho, CancellationToken ct = default);
    Task<CertificadoDto?> ValidarCertificadoAsync(string codigo, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    /// <summary>Grava as alterações e informa ao banco quem fez (usado pela auditoria).</summary>
    Task SalvarAsync(int? usuarioId = null, CancellationToken ct = default);
}

public interface ISenhaHasher
{
    string GerarHash(string senha);
    bool Verificar(string senha, string hash);
    /// <summary>Indica se o hash foi gerado com parâmetros antigos e deve ser refeito no próximo login.</summary>
    bool PrecisaAtualizar(string hash);
}

public interface ITokenService
{
    (string Token, DateTime ExpiraEm) Gerar(Usuario usuario);
}
