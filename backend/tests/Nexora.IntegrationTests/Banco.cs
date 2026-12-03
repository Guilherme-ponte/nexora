using System.Data;
using Microsoft.Data.SqlClient;
using Xunit;

// Todos os testes usam o mesmo banco: rodam um de cada vez.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Nexora.IntegrationTests;

/// <summary>
/// Acesso direto ao banco para preparar os cenários e conferir os resultados.
/// Cada teste cria os próprios alunos e cursos, para não depender da ordem
/// de execução nem dos dados de demonstração.
/// </summary>
internal static class Banco
{
    /// <summary>Conexão administrativa (sa), usada para preparar os dados.</summary>
    public static string ConexaoAdmin => Variavel("NEXORA_TESTE_CONEXAO_SA");

    /// <summary>Conexão da API (usuário nexora_api, com privilégio mínimo).</summary>
    public static string ConexaoApi => Variavel("ConnectionStrings__Nexora");

    private static string Variavel(string nome) =>
        Environment.GetEnvironmentVariable(nome) is { Length: > 0 } valor
            ? valor
            : throw new InvalidOperationException($"Defina a variável de ambiente {nome} (veja o README dos testes de integração).");

    public static async Task<SqlConnection> AbrirAsync(string? conexao = null)
    {
        var c = new SqlConnection(conexao ?? ConexaoAdmin);
        await c.OpenAsync();
        return c;
    }

    private static SqlCommand Comando(SqlConnection c, string sql, (string Nome, object? Valor)[] parametros)
    {
        var cmd = new SqlCommand(sql, c);
        foreach (var (nome, valor) in parametros)
            cmd.Parameters.AddWithValue(nome, valor ?? DBNull.Value);
        return cmd;
    }

    public static async Task<int> InteiroAsync(string sql, params (string, object?)[] parametros)
    {
        await using var c = await AbrirAsync();
        await using var cmd = Comando(c, sql, parametros);
        var valor = await cmd.ExecuteScalarAsync();
        return valor is null or DBNull ? 0 : Convert.ToInt32(valor);
    }

    public static async Task<string?> TextoAsync(string sql, params (string, object?)[] parametros)
    {
        await using var c = await AbrirAsync();
        await using var cmd = Comando(c, sql, parametros);
        var valor = await cmd.ExecuteScalarAsync();
        return valor is null or DBNull ? null : Convert.ToString(valor);
    }

    public static async Task ExecutarAsync(string sql, params (string, object?)[] parametros)
    {
        await using var c = await AbrirAsync();
        await using var cmd = Comando(c, sql, parametros);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Cria um aluno novo e devolve o Id.</summary>
    public static Task<int> NovoAlunoAsync() =>
        InteiroAsync(
            "INSERT INTO dbo.Usuarios (Nome, Email, SenhaHash, Papel) VALUES (N'Aluno de Teste', @Email, N'sem-senha', N'Aluno'); " +
            "SELECT CAST(SCOPE_IDENTITY() AS INT);",
            ("@Email", $"teste-{Guid.NewGuid():N}@nexora.com"));

    /// <summary>Cria um curso do professor 6 com a quantidade de aulas pedida.</summary>
    public static async Task<int> NovoCursoAsync(int aulas, string status = "Publicado")
    {
        var cursoId = await InteiroAsync(
            "INSERT INTO dbo.Cursos (ProfessorId, CategoriaId, Titulo, Descricao, Preco, Status) " +
            "VALUES (6, 1, N'Curso de teste', N'Criado pelos testes de integração.', 10.00, @Status); " +
            "SELECT CAST(SCOPE_IDENTITY() AS INT);",
            ("@Status", status));

        if (aulas > 0)
            await ExecutarAsync(
                "INSERT INTO dbo.Aulas (CursoId, Titulo, Ordem) " +
                "SELECT @CursoId, CONCAT(N'Aula ', n), n " +
                "FROM (SELECT TOP (@Aulas) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n FROM sys.all_objects) x;",
                ("@CursoId", cursoId), ("@Aulas", aulas));
        return cursoId;
    }

    /// <summary>Chama dbo.sp_MatricularAluno e devolve o Id da matrícula.</summary>
    public static async Task<int> MatricularAsync(int alunoId, int cursoId)
    {
        await using var c = await AbrirAsync();
        await using var cmd = new SqlCommand("dbo.sp_MatricularAluno", c) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@AlunoId", alunoId);
        cmd.Parameters.AddWithValue("@CursoId", cursoId);
        var saida = cmd.Parameters.Add("@MatriculaId", SqlDbType.Int);
        saida.Direction = ParameterDirection.Output;
        await cmd.ExecuteNonQueryAsync();
        return (int)saida.Value;
    }

    /// <summary>Chama dbo.sp_ConcluirAula.</summary>
    public static async Task ConcluirAulaAsync(int alunoId, int aulaId)
    {
        await using var c = await AbrirAsync();
        await using var cmd = new SqlCommand("dbo.sp_ConcluirAula", c) { CommandType = CommandType.StoredProcedure };
        cmd.Parameters.AddWithValue("@AlunoId", alunoId);
        cmd.Parameters.AddWithValue("@AulaId", aulaId);
        await cmd.ExecuteNonQueryAsync();
    }

    public static Task<int> PrimeiraAulaAsync(int cursoId) =>
        InteiroAsync("SELECT MIN(Id) FROM dbo.Aulas WHERE CursoId = @CursoId;", ("@CursoId", cursoId));

    public static async Task<List<int>> AulasAsync(int cursoId)
    {
        await using var c = await AbrirAsync();
        await using var cmd = new SqlCommand("SELECT Id FROM dbo.Aulas WHERE CursoId = @CursoId ORDER BY Ordem;", c);
        cmd.Parameters.AddWithValue("@CursoId", cursoId);
        var ids = new List<int>();
        await using var leitor = await cmd.ExecuteReaderAsync();
        while (await leitor.ReadAsync()) ids.Add(leitor.GetInt32(0));
        return ids;
    }

    public static Task<int> PagamentosAsync(int alunoId, int cursoId) =>
        InteiroAsync("SELECT COUNT(*) FROM dbo.Pagamentos WHERE AlunoId = @A AND CursoId = @C;", ("@A", alunoId), ("@C", cursoId));

    public static Task<int> ProgressoAsync(int matriculaId) =>
        InteiroAsync("SELECT Progresso FROM dbo.Matriculas WHERE Id = @Id;", ("@Id", matriculaId));

    /// <summary>Verifica se a exceção contém o erro de número informado (THROW 5xxxx ou erro do SQL Server).</summary>
    public static bool TemErro(SqlException ex, int numero) =>
        ex.Errors.Cast<SqlError>().Any(e => e.Number == numero);
}
