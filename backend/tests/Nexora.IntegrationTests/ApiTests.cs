using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Nexora.Application.Dtos;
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
}
