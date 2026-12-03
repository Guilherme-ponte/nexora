using Microsoft.Data.SqlClient;
using Xunit;

namespace Nexora.IntegrationTests;

/// <summary>
/// Testes de integração das procedures, triggers e permissões do banco
/// (database/nexora.sql), executados contra um SQL Server real.
/// </summary>
public class MatriculaNoBancoTests
{
    [Fact]
    public async Task Matricula_cria_pagamento_e_atualiza_total_de_alunos()
    {
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 3);

        var matricula = await Banco.MatricularAsync(aluno, curso);

        Assert.True(matricula > 0);
        Assert.Equal(1, await Banco.PagamentosAsync(aluno, curso));
        Assert.Equal("Aprovado", await Banco.TextoAsync(
            "SELECT Status FROM dbo.Pagamentos WHERE AlunoId = @A AND CursoId = @C;", ("@A", aluno), ("@C", curso)));
        // trg_Matriculas_TotalAlunos
        Assert.Equal(1, await Banco.InteiroAsync("SELECT TotalAlunos FROM dbo.Cursos WHERE Id = @C;", ("@C", curso)));
    }

    [Fact]
    public async Task Matricula_duplicada_e_recusada_sem_novo_pagamento()
    {
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 3);
        await Banco.MatricularAsync(aluno, curso);

        var ex = await Assert.ThrowsAsync<SqlException>(() => Banco.MatricularAsync(aluno, curso));

        Assert.True(Banco.TemErro(ex, 50003));
        Assert.Equal(1, await Banco.PagamentosAsync(aluno, curso));
    }

    [Fact]
    public async Task Compras_simultaneas_geram_um_unico_pagamento()
    {
        // Correção da seção 9.7: sem UPDLOCK e HOLDLOCK, as duas chamadas
        // passavam pela verificação ao mesmo tempo e cobravam duas vezes.
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 3);

        async Task<bool> Tentar()
        {
            try { await Banco.MatricularAsync(aluno, curso); return true; }
            catch (SqlException ex) when (Banco.TemErro(ex, 50003) || Banco.TemErro(ex, 1205)) { return false; }
        }

        var resultados = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => Tentar())));

        Assert.Equal(1, resultados.Count(ok => ok));
        Assert.Equal(1, await Banco.PagamentosAsync(aluno, curso));
        Assert.Equal(1, await Banco.InteiroAsync(
            "SELECT COUNT(*) FROM dbo.Matriculas WHERE AlunoId = @A AND CursoId = @C;", ("@A", aluno), ("@C", curso)));
    }

    [Fact]
    public async Task Curso_em_rascunho_nao_aceita_matricula()
    {
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 2, status: "Rascunho");

        var ex = await Assert.ThrowsAsync<SqlException>(() => Banco.MatricularAsync(aluno, curso));

        Assert.True(Banco.TemErro(ex, 50002));
        Assert.Equal(0, await Banco.PagamentosAsync(aluno, curso));
    }
}

public class ProgressoNoBancoTests
{
    [Fact]
    public async Task Aluno_sem_matricula_nao_conclui_aula()
    {
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 2);
        var aula = await Banco.PrimeiraAulaAsync(curso);

        var ex = await Assert.ThrowsAsync<SqlException>(() => Banco.ConcluirAulaAsync(aluno, aula));

        Assert.True(Banco.TemErro(ex, 50005));
    }

    [Fact]
    public async Task Concluir_a_mesma_aula_duas_vezes_nao_duplica()
    {
        // Base da sincronização do app: reenviar uma aula já registrada não muda nada.
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 3);
        var matricula = await Banco.MatricularAsync(aluno, curso);
        var aula = await Banco.PrimeiraAulaAsync(curso);

        await Banco.ConcluirAulaAsync(aluno, aula);
        await Banco.ConcluirAulaAsync(aluno, aula);

        Assert.Equal(1, await Banco.InteiroAsync(
            "SELECT COUNT(*) FROM dbo.ProgressoAulas WHERE MatriculaId = @M;", ("@M", matricula)));
        Assert.Equal(33, await Banco.ProgressoAsync(matricula));
    }

    [Fact]
    public async Task Conclusoes_simultaneas_da_mesma_aula_sao_aceitas_sem_duplicar()
    {
        // Correção: antes, a segunda conclusão simultânea batia na chave primária (erro 500).
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 3);
        var matricula = await Banco.MatricularAsync(aluno, curso);
        var aula = await Banco.PrimeiraAulaAsync(curso);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => Banco.ConcluirAulaAsync(aluno, aula))));

        Assert.Equal(1, await Banco.InteiroAsync(
            "SELECT COUNT(*) FROM dbo.ProgressoAulas WHERE MatriculaId = @M;", ("@M", matricula)));
        Assert.Equal(33, await Banco.ProgressoAsync(matricula));
    }

    [Fact]
    public async Task Concluir_todas_as_aulas_emite_o_certificado()
    {
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 3);
        var matricula = await Banco.MatricularAsync(aluno, curso);

        foreach (var aula in await Banco.AulasAsync(curso))
            await Banco.ConcluirAulaAsync(aluno, aula);

        Assert.Equal(100, await Banco.ProgressoAsync(matricula));
        Assert.Equal(1, await Banco.InteiroAsync(
            "SELECT COUNT(*) FROM dbo.Matriculas WHERE Id = @M AND ConcluidoEm IS NOT NULL;", ("@M", matricula)));
        var codigo = await Banco.TextoAsync("SELECT Codigo FROM dbo.Certificados WHERE MatriculaId = @M;", ("@M", matricula));
        Assert.NotNull(codigo);
        Assert.Equal(12, codigo!.Length);
    }

    [Fact]
    public async Task Progresso_de_199_de_200_aulas_fica_em_99_sem_certificado()
    {
        // Correção da seção 9.7: antes, o arredondamento chegava a 100% e emitia o certificado.
        var aluno = await Banco.NovoAlunoAsync();
        var curso = await Banco.NovoCursoAsync(aulas: 200);
        var matricula = await Banco.MatricularAsync(aluno, curso);

        await Banco.ExecutarAsync(
            "INSERT INTO dbo.ProgressoAulas (MatriculaId, AulaId) " +
            "SELECT TOP (199) @M, Id FROM dbo.Aulas WHERE CursoId = @C ORDER BY Ordem;",
            ("@M", matricula), ("@C", curso));

        Assert.Equal(99, await Banco.ProgressoAsync(matricula));
        Assert.Equal(0, await Banco.InteiroAsync("SELECT COUNT(*) FROM dbo.Certificados WHERE MatriculaId = @M;", ("@M", matricula)));

        var ultima = await Banco.InteiroAsync("SELECT MAX(Id) FROM dbo.Aulas WHERE CursoId = @C;", ("@C", curso));
        await Banco.ConcluirAulaAsync(aluno, ultima);

        Assert.Equal(100, await Banco.ProgressoAsync(matricula));
        Assert.Equal(1, await Banco.InteiroAsync("SELECT COUNT(*) FROM dbo.Certificados WHERE MatriculaId = @M;", ("@M", matricula)));
    }

    [Fact]
    public async Task Aula_de_outro_curso_e_bloqueada_pelo_trigger()
    {
        var aluno = await Banco.NovoAlunoAsync();
        var cursoA = await Banco.NovoCursoAsync(aulas: 2);
        var cursoB = await Banco.NovoCursoAsync(aulas: 2);
        var matricula = await Banco.MatricularAsync(aluno, cursoA);
        var aulaDeB = await Banco.PrimeiraAulaAsync(cursoB);

        var ex = await Assert.ThrowsAsync<SqlException>(() => Banco.ExecutarAsync(
            "INSERT INTO dbo.ProgressoAulas (MatriculaId, AulaId) VALUES (@M, @Aula);",
            ("@M", matricula), ("@Aula", aulaDeB)));

        Assert.True(Banco.TemErro(ex, 50007));
        Assert.Equal(0, await Banco.ProgressoAsync(matricula));
    }
}

public class AuditoriaNoBancoTests
{
    [Fact]
    public async Task Mudanca_de_preco_fica_registrada_na_auditoria()
    {
        var curso = await Banco.NovoCursoAsync(aulas: 1);

        await Banco.ExecutarAsync("UPDATE dbo.Cursos SET Preco = 25.00 WHERE Id = @C;", ("@C", curso));

        Assert.Equal(1, await Banco.InteiroAsync(
            "SELECT COUNT(*) FROM dbo.LogAuditoria WHERE Tabela = N'Cursos' AND RegistroId = @C " +
            "AND Acao = N'UPDATE' AND Detalhes LIKE N'%Preço%';", ("@C", curso)));
    }

    [Theory]
    [InlineData("UPDATE dbo.LogAuditoria SET Detalhes = N'alterado' WHERE Id = (SELECT MIN(Id) FROM dbo.LogAuditoria);")]
    [InlineData("DELETE FROM dbo.LogAuditoria WHERE Id = (SELECT MIN(Id) FROM dbo.LogAuditoria);")]
    public async Task Api_nao_altera_nem_apaga_a_auditoria(string sql)
    {
        // Correção da seção 9.7: DENY UPDATE, DELETE para o usuário nexora_api.
        await using var conexao = await Banco.AbrirAsync(Banco.ConexaoApi);
        await using var cmd = new SqlCommand(sql, conexao);

        var ex = await Assert.ThrowsAsync<SqlException>(() => cmd.ExecuteNonQueryAsync());

        Assert.True(Banco.TemErro(ex, 229)); // 229 = permissão negada
    }
}
