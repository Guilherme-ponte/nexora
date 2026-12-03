using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexora.Application.Dtos;
using Nexora.Infrastructure.Data;
using Xunit;

namespace Nexora.IntegrationTests;

/// <summary>
/// Testes de integração da API: sobem a aplicação em memória
/// (WebApplicationFactory) ligada ao SQL Server real e fazem
/// requisições HTTP de ponta a ponta (controller, serviço, banco).
/// A conexão e a chave do JWT vêm das variáveis de ambiente
/// ConnectionStrings__Nexora e Jwt__Chave.
/// </summary>
public class ApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _fabrica;

    public ApiTests(WebApplicationFactory<Program> fabrica) => _fabrica = fabrica;

    [Fact]
    public async Task Health_responde_200_com_o_banco_conectado()
    {
        var cliente = _fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Catalogo_lista_os_cursos_publicados()
    {
        var cliente = _fabrica.CreateClient();

        var pagina = await cliente.GetFromJsonAsync<PaginaDto<CursoResumoDto>>("/api/cursos");

        Assert.NotNull(pagina);
        Assert.True(pagina!.Total >= 6);
        Assert.Contains(pagina.Itens, c => c.Id == 1);
    }

    [Fact]
    public async Task Rota_protegida_sem_token_responde_401()
    {
        var cliente = _fabrica.CreateClient();

        var resposta = await cliente.PostAsJsonAsync("/api/matriculas", new MatricularRequest(6));

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Aluno_se_cadastra_compra_e_conclui_aula_pela_api()
    {
        var cliente = _fabrica.CreateClient();

        // 1. Cadastro (POST /api/auth/registrar)
        var registro = await cliente.PostAsJsonAsync("/api/auth/registrar",
            new RegistroRequest("Aluno da API", $"api-{Guid.NewGuid():N}@nexora.com", "SenhaForte2026", "Aluno"));
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        var auth = await registro.Content.ReadFromJsonAsync<AuthResponse>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);

        // 2. Compra e matrícula no curso 6 (6 aulas) — sp_MatricularAluno
        var compra = await cliente.PostAsJsonAsync("/api/matriculas", new MatricularRequest(6));
        Assert.Equal(HttpStatusCode.Created, compra.StatusCode);
        var matricula = await compra.Content.ReadFromJsonAsync<MatriculaDto>();
        Assert.Equal(6, matricula!.CursoId);
        Assert.Equal(auth.Usuario.Id, matricula.AlunoId);

        // 3. Conclusão da aula 38 — sp_ConcluirAula e trigger de progresso (1 de 6 = 17%)
        var conclusao = await cliente.PostAsJsonAsync("/api/progresso", new ConcluirAulaRequest(38));
        Assert.Equal(HttpStatusCode.OK, conclusao.StatusCode);
        var progresso = await conclusao.Content.ReadFromJsonAsync<ProgressoDto>();
        Assert.Equal(matricula.Id, progresso!.MatriculaId);
        Assert.Equal(17, progresso.Progresso);
        Assert.False(progresso.Concluido);

        // 4. Segunda compra do mesmo curso é recusada (regra de negócio → 400)
        var repetida = await cliente.PostAsJsonAsync("/api/matriculas", new MatricularRequest(6));
        Assert.Equal(HttpStatusCode.BadRequest, repetida.StatusCode);
    }

    [Fact]
    public async Task Aluno_nao_acessa_o_painel_do_professor()
    {
        var cliente = _fabrica.CreateClient();
        var login = await cliente.PostAsJsonAsync("/api/auth/login", new LoginRequest("student@nexora.com", "123456"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var auth = await login.Content.ReadFromJsonAsync<AuthResponse>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);

        var resposta = await cliente.GetAsync("/api/professor/dashboard");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    private async Task<(HttpClient Cliente, AuthResponse Auth, string Email)> NovoAlunoLogadoAsync(string nome)
    {
        var cliente = _fabrica.CreateClient();
        var email = $"api-{Guid.NewGuid():N}@nexora.com";
        var registro = await cliente.PostAsJsonAsync("/api/auth/registrar", new RegistroRequest(nome, email, "SenhaForte2026", "Aluno"));
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        var auth = (await registro.Content.ReadFromJsonAsync<AuthResponse>())!;
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (cliente, auth, email);
    }

    [Fact]
    public async Task Conta_bloqueada_perde_o_acesso_mesmo_com_token_valido()
    {
        var (cliente, _, email) = await NovoAlunoLogadoAsync("Aluno Bloqueado");
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/usuarios/me")).StatusCode);

        // O administrador bloqueia a conta; o token emitido antes continua dentro da validade.
        await Banco.ExecutarAsync("UPDATE dbo.Usuarios SET Ativo = 0 WHERE Email = @E;", ("@E", email));

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/usuarios/me")).StatusCode);
    }

    [Fact]
    public async Task Login_refaz_o_hash_antigo_com_600_mil_iteracoes()
    {
        var cliente = _fabrica.CreateClient();
        Assert.StartsWith("PBKDF2-SHA256$", await Banco.TextoAsync(
            "SELECT SenhaHash FROM dbo.Usuarios WHERE Email = N'julia@nexora.com';"));

        var login = await cliente.PostAsJsonAsync("/api/auth/login", new LoginRequest("julia@nexora.com", "123456"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var hash = await Banco.TextoAsync("SELECT SenhaHash FROM dbo.Usuarios WHERE Email = N'julia@nexora.com';");
        Assert.StartsWith("PBKDF2-SHA256$600000$", hash);

        // A senha continua a mesma depois da troca do hash.
        var deNovo = await cliente.PostAsJsonAsync("/api/auth/login", new LoginRequest("julia@nexora.com", "123456"));
        Assert.Equal(HttpStatusCode.OK, deNovo.StatusCode);
    }

    [Fact]
    public async Task Aluno_baixa_e_exclui_os_proprios_dados()
    {
        var (cliente, auth, email) = await NovoAlunoLogadoAsync("Aluno LGPD");
        Assert.Equal(HttpStatusCode.Created, (await cliente.PostAsJsonAsync("/api/matriculas", new MatricularRequest(6))).StatusCode);

        // Acesso e portabilidade (LGPD, art. 18, II e V)
        var dados = await cliente.GetFromJsonAsync<DadosPessoaisDto>("/api/usuarios/me/dados");
        Assert.NotNull(dados);
        Assert.Equal(email, dados!.Usuario.Email);
        Assert.Contains(dados.Matriculas, m => m.CursoId == 6);
        Assert.Contains(dados.Pagamentos, p => p.CursoId == 6 && p.Valor == 69.90m);

        // Eliminação (LGPD, art. 18, VI): dados pessoais anonimizados e acesso bloqueado
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.DeleteAsync("/api/usuarios/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/usuarios/me")).StatusCode);

        var emailNoBanco = await Banco.TextoAsync("SELECT Email FROM dbo.Usuarios WHERE Id = @Id;", ("@Id", auth.Usuario.Id));
        Assert.StartsWith("removido-", emailNoBanco);
        // O pagamento continua registrado, sem dados pessoais (obrigação fiscal).
        Assert.Equal(1, await Banco.PagamentosAsync(auth.Usuario.Id, 6));
    }

    [Fact]
    public async Task Edicoes_simultaneas_do_mesmo_curso_geram_conflito()
    {
        var cursoId = await Banco.NovoCursoAsync(aulas: 1);

        // Duas pessoas abrem o mesmo curso ao mesmo tempo (dois contextos independentes).
        using var escopo1 = _fabrica.Services.CreateScope();
        using var escopo2 = _fabrica.Services.CreateScope();
        var db1 = escopo1.ServiceProvider.GetRequiredService<NexoraDbContext>();
        var db2 = escopo2.ServiceProvider.GetRequiredService<NexoraDbContext>();
        var curso1 = await db1.Cursos.FirstAsync(c => c.Id == cursoId);
        var curso2 = await db2.Cursos.FirstAsync(c => c.Id == cursoId);

        curso1.AtualizarDados(curso1.CategoriaId, "Título salvo primeiro", curso1.Descricao, curso1.Nivel, 20m, curso1.Miniatura, curso1.CargaHoraria);
        await db1.SaveChangesAsync();

        curso2.AtualizarDados(curso2.CategoriaId, "Título salvo depois", curso2.Descricao, curso2.Nivel, 30m, curso2.Miniatura, curso2.CargaHoraria);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());

        // A primeira gravação não foi apagada pela segunda.
        Assert.Equal("Título salvo primeiro", await Banco.TextoAsync("SELECT Titulo FROM dbo.Cursos WHERE Id = @C;", ("@C", cursoId)));
    }
}
