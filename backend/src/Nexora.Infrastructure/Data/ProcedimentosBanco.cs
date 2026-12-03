using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Nexora.Application.Abstractions;
using Nexora.Application.Dtos;
using Nexora.Domain.Common;

namespace Nexora.Infrastructure.Data;

/// <summary>
/// Executa as procedures do SQL Server com ADO.NET (mais rápido e
/// previsível que o EF para consultas de leitura e regras no banco).
/// </summary>
public class ProcedimentosBanco : IProcedimentosBanco
{
    private readonly NexoraDbContext _db;

    public ProcedimentosBanco(NexoraDbContext db) => _db = db;

    public async Task<PaginaDto<CursoResumoDto>> CatalogoAsync(string? busca, string? categoria, int pagina, int tamanho, CancellationToken ct = default)
    {
        var total = 0;
        var itens = await ExecutarAsync("dbo.sp_CatalogoCursos", r =>
        {
            total = r.Int("TotalRegistros");
            return new CursoResumoDto(
                r.Int("Id"), r.Texto("Titulo"), r.Texto("Descricao"), r.Texto("Nivel"), r.Decimal("Preco"),
                r.Texto("Miniatura"), r.TextoOuNulo("CargaHoraria"), r.Decimal("AvaliacaoMedia"),
                r.Int("TotalAulas"), r.Int("TotalAlunos"), r.Int("ProfessorId"), r.Texto("ProfessorNome"),
                r.Texto("Categoria"));
        }, ct,
            Param("@Busca", string.IsNullOrWhiteSpace(busca) ? null : busca.Trim()),
            Param("@Categoria", string.IsNullOrWhiteSpace(categoria) ? null : categoria.Trim()),
            Param("@Pagina", pagina),
            Param("@TamanhoPagina", tamanho));

        return new PaginaDto<CursoResumoDto>(itens, pagina, tamanho, total);
    }

    public async Task<MatriculaDto> MatricularAsync(int alunoId, int cursoId, string metodo, CancellationToken ct = default)
    {
        var saida = new SqlParameter("@MatriculaId", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var linhas = await ExecutarAsync("dbo.sp_MatricularAluno",
            r => new MatriculaDto(r.Int("Id"), r.Int("AlunoId"), r.Int("CursoId"), r.Byte("Progresso"), r.Data("MatriculadoEm")),
            ct, Param("@AlunoId", alunoId), Param("@CursoId", cursoId), Param("@Metodo", metodo), Param("@GatewayId", null), saida);
        return linhas.Single();
    }

    public async Task<ProgressoDto> ConcluirAulaAsync(int alunoId, int aulaId, DateTime? concluidaEm, CancellationToken ct = default)
    {
        var linhas = await ExecutarAsync("dbo.sp_ConcluirAula",
            r => new ProgressoDto(r.Int("MatriculaId"), r.Int("CursoId"), r.Byte("Progresso"), r.Bool("Concluido"), r.TextoOuNulo("CertificadoCodigo")),
            ct, Param("@AlunoId", alunoId), Param("@AulaId", aulaId), Param("@ConcluidaEm", concluidaEm));
        return linhas.Single();
    }

    public async Task<CertificadoDto> EmitirCertificadoAsync(int matriculaId, CancellationToken ct = default)
    {
        var linhas = await ExecutarAsync("dbo.sp_EmitirCertificado", MapearCertificado, ct, Param("@MatriculaId", matriculaId));
        return linhas.Single();
    }

    public Task<IReadOnlyList<CursoDashboardDto>> DashboardProfessorAsync(int professorId, decimal percentualRepasse, CancellationToken ct = default)
        => ExecutarAsync("dbo.sp_DashboardProfessor", r => new CursoDashboardDto(
                r.Int("CursoId"), r.Texto("Titulo"), r.Texto("Status"), r.Decimal("Preco"), r.Int("TotalAulas"),
                r.Int("TotalAlunos"), r.Int("Vendas"), r.Decimal("ReceitaBruta"), r.Decimal("Repasse"), r.Decimal("ProgressoMedio")),
            ct, Param("@ProfessorId", professorId), Param("@PercentualRepasse", percentualRepasse));

    public Task<IReadOnlyList<AlunoDoProfessorDto>> AlunosDoProfessorAsync(int professorId, CancellationToken ct = default)
        => ExecutarAsync("dbo.sp_AlunosDoProfessor", r => new AlunoDoProfessorDto(
                r.Int("MatriculaId"), r.Int("AlunoId"), r.Texto("Nome"), r.Texto("Email"), r.Texto("Cor").Trim(),
                r.Int("CursoId"), r.Texto("Curso"), r.Byte("Progresso"), r.Data("MatriculadoEm")),
            ct, Param("@ProfessorId", professorId));

    public Task<IReadOnlyList<ReceitaMensalDto>> RelatorioReceitaAsync(int ano, CancellationToken ct = default)
        => ExecutarAsync("dbo.sp_RelatorioReceitaMensal",
            r => new ReceitaMensalDto(r.Int("Mes"), r.Texto("Categoria"), r.Int("Vendas"), r.Decimal("Receita")),
            ct, Param("@Ano", ano));

    public async Task<IReadOnlyList<LogAuditoriaDto>> AuditoriaAsync(int pagina, int tamanho, CancellationToken ct = default)
    {
        const string sql = @"SELECT Id, Tabela, RegistroId, Acao, Detalhes, UsuarioId, Data
                             FROM dbo.LogAuditoria ORDER BY Id DESC
                             OFFSET (@Pagina - 1) * @Tamanho ROWS FETCH NEXT @Tamanho ROWS ONLY";
        return await ExecutarAsync(sql, r => new LogAuditoriaDto(
                r.Long("Id"), r.Texto("Tabela"), r.Int("RegistroId"), r.Texto("Acao"), r.TextoOuNulo("Detalhes"),
                r.IntOuNulo("UsuarioId"), r.Data("Data")),
            ct, CommandType.Text, Param("@Pagina", pagina), Param("@Tamanho", tamanho));
    }

    public async Task<CertificadoDto?> ValidarCertificadoAsync(string codigo, CancellationToken ct = default)
    {
        const string sql = @"SELECT c.Codigo, c.EmitidoEm, u.Nome AS Aluno, cu.Titulo AS Curso, cu.CargaHoraria
                             FROM dbo.Certificados c
                             JOIN dbo.Matriculas m ON m.Id = c.MatriculaId
                             JOIN dbo.Usuarios u   ON u.Id = m.AlunoId
                             JOIN dbo.Cursos cu    ON cu.Id = m.CursoId
                             WHERE c.Codigo = @Codigo";
        var linhas = await ExecutarAsync(sql, MapearCertificado, ct, CommandType.Text, Param("@Codigo", codigo));
        return linhas.FirstOrDefault();
    }

    // ------------------------------------------------------------------

    private static CertificadoDto MapearCertificado(DbDataReader r) =>
        new(r.Texto("Codigo").Trim(), r.Data("EmitidoEm"), r.Texto("Aluno"), r.Texto("Curso"), r.TextoOuNulo("CargaHoraria"));

    private static SqlParameter Param(string nome, object? valor) => new(nome, valor ?? DBNull.Value);

    private Task<IReadOnlyList<T>> ExecutarAsync<T>(string procedure, Func<DbDataReader, T> mapear,
                                                   CancellationToken ct, params SqlParameter[] parametros)
        => ExecutarAsync(procedure, mapear, ct, CommandType.StoredProcedure, parametros);

    private async Task<IReadOnlyList<T>> ExecutarAsync<T>(string comandoTexto, Func<DbDataReader, T> mapear,
                                                         CancellationToken ct, CommandType tipo, params SqlParameter[] parametros)
    {
        var conexao = _db.Database.GetDbConnection();
        var abriuAqui = conexao.State != ConnectionState.Open;
        if (abriuAqui) await conexao.OpenAsync(ct);

        try
        {
            await using var comando = conexao.CreateCommand();
            comando.CommandText = comandoTexto;
            comando.CommandType = tipo;
            comando.Parameters.AddRange(parametros);

            var resultado = new List<T>();
            await using var leitor = await comando.ExecuteReaderAsync(ct);
            while (await leitor.ReadAsync(ct))
                resultado.Add(mapear(leitor));
            return resultado;
        }
        catch (SqlException ex) when (ex.Number >= 50000)
        {
            // Erros de regra lançados pelas procedures com THROW 5xxxx.
            if (ex.Number is 50001 or 50002 or 50004)
                throw new NaoEncontradoException(ex.Message);
            throw new DomainException(ex.Message);
        }
        finally
        {
            if (abriuAqui) await conexao.CloseAsync();
        }
    }
}

/// <summary>Leitura de colunas por nome, sem repetir GetOrdinal em todo lugar.</summary>
internal static class LeitorExtensions
{
    public static int Int(this DbDataReader r, string c) => Convert.ToInt32(r[c]);
    public static long Long(this DbDataReader r, string c) => Convert.ToInt64(r[c]);
    public static int? IntOuNulo(this DbDataReader r, string c) => r[c] is DBNull ? null : Convert.ToInt32(r[c]);
    public static byte Byte(this DbDataReader r, string c) => Convert.ToByte(r[c]);
    public static bool Bool(this DbDataReader r, string c) => Convert.ToBoolean(r[c]);
    public static decimal Decimal(this DbDataReader r, string c) => Convert.ToDecimal(r[c]);
    public static DateTime Data(this DbDataReader r, string c) => DateTime.SpecifyKind(Convert.ToDateTime(r[c]), DateTimeKind.Utc);
    public static string Texto(this DbDataReader r, string c) => r[c] is DBNull ? string.Empty : Convert.ToString(r[c])!;
    public static string? TextoOuNulo(this DbDataReader r, string c) => r[c] is DBNull ? null : Convert.ToString(r[c]);
}
