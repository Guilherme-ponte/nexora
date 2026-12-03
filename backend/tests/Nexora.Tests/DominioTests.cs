using Nexora.Domain.Common;
using Nexora.Domain.Entities;
using Nexora.Infrastructure.Security;
using Xunit;

namespace Nexora.Tests;

public class CursoTests
{
    private static Curso NovoCurso() =>
        new(professorId: 6, categoriaId: 1, titulo: "JavaScript Completo", descricao: "Do zero ao avançado.",
            nivel: "Iniciante", preco: 89.90m, miniatura: "js", cargaHoraria: "40h");

    [Fact]
    public void Curso_novo_comeca_como_rascunho()
    {
        var curso = NovoCurso();
        Assert.Equal(StatusCurso.Rascunho, curso.Status);
    }

    [Fact]
    public void Nao_publica_curso_sem_aulas()
    {
        var curso = NovoCurso();
        Assert.Throws<DomainException>(() => curso.Publicar());
    }

    [Fact]
    public void Publica_curso_com_aulas()
    {
        var curso = NovoCurso();
        curso.DefinirAulas(new[] { ("Introdução", TipoAula.Video, 15), ("Projeto final", TipoAula.Projeto, 60) });
        curso.Publicar();
        Assert.Equal(StatusCurso.Publicado, curso.Status);
        Assert.Equal(2, curso.Aulas.Count);
    }

    [Fact]
    public void Redefinir_aulas_mantem_as_existentes_e_remove_as_sobrando()
    {
        var curso = NovoCurso();
        curso.DefinirAulas(new[] { ("A", TipoAula.Video, 10), ("B", TipoAula.Video, 10), ("C", TipoAula.Quiz, 5) });
        var primeira = curso.Aulas.First(a => a.Ordem == 1);

        curso.DefinirAulas(new[] { ("A revisada", TipoAula.Video, 12), ("B", TipoAula.Video, 10) });

        Assert.Equal(2, curso.Aulas.Count);
        Assert.Same(primeira, curso.Aulas.First(a => a.Ordem == 1));
        Assert.Equal("A revisada", primeira.Titulo);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10000)]
    public void Preco_fora_do_limite_e_rejeitado(int preco)
    {
        Assert.Throws<DomainException>(() =>
            new Curso(6, 1, "Curso de teste", "Descrição", "Iniciante", preco, "js", null));
    }

    [Fact]
    public void Somente_o_dono_edita()
    {
        var curso = NovoCurso();
        Assert.True(curso.PertenceA(6));
        Assert.False(curso.PertenceA(7));
    }
}

public class UsuarioTests
{
    [Fact]
    public void Cada_subclasse_informa_o_seu_papel()
    {
        Usuario aluno = new Aluno("Carlos Silva", "carlos@nexora.com", "hash");
        Usuario professor = new Professor("Roberto Lima", "roberto@nexora.com", "hash");
        Usuario admin = new Administrador("Admin Nexora", "admin@nexora.com", "hash");

        Assert.Equal(PapelUsuario.Aluno, aluno.Papel);
        Assert.False(aluno.PodeCriarCursos);
        Assert.Equal(PapelUsuario.Professor, professor.Papel);
        Assert.True(professor.PodeCriarCursos);
        Assert.True(admin.PodeCriarCursos);
    }

    [Fact]
    public void Email_e_normalizado()
    {
        var aluno = new Aluno("Ana Souza", "  Ana@Nexora.COM ", "hash");
        Assert.Equal("ana@nexora.com", aluno.Email);
    }

    [Fact]
    public void Nome_curto_e_rejeitado()
    {
        Assert.Throws<DomainException>(() => new Aluno("Al", "al@nexora.com", "hash"));
    }
}

public class MatriculaTests
{
    [Theory]
    [InlineData(0, 7, 0)]
    [InlineData(5, 7, 71)]
    [InlineData(7, 7, 100)]
    [InlineData(1, 3, 33)]
    [InlineData(0, 0, 0)]
    [InlineData(199, 200, 99)]
    public void Progresso_e_calculado_como_no_banco(int feitas, int total, int esperado)
    {
        Assert.Equal(esperado, (int)Matricula.CalcularProgresso(feitas, total));
    }
}

public class SenhaHasherTests
{
    private readonly Pbkdf2SenhaHasher _hasher = new();

    [Fact]
    public void Hash_confere_com_a_senha_certa()
    {
        var hash = _hasher.GerarHash("SenhaForte!2026");
        Assert.True(_hasher.Verificar("SenhaForte!2026", hash));
        Assert.False(_hasher.Verificar("senha-errada", hash));
    }

    [Fact]
    public void Mesma_senha_gera_hashes_diferentes()
    {
        Assert.NotEqual(_hasher.GerarHash("123456"), _hasher.GerarHash("123456"));
    }

    [Fact]
    public void Confere_o_hash_dos_dados_iniciais_do_banco()
    {
        // Mesmo hash gravado em database/nexora.sql para o usuário 1 (senha 123456).
        const string hashDoScript = "PBKDF2-SHA256$100000$h98zpMq9Iuw7skVDpqAY0A==$LvoNdig4Nhf4k89r3gaY6qnL6ml26qmf3fhSlH/osoA=";
        Assert.True(_hasher.Verificar("123456", hashDoScript));
    }

    [Fact]
    public void Hash_mal_formado_nao_quebra()
    {
        Assert.False(_hasher.Verificar("123456", "texto-qualquer"));
    }
}
