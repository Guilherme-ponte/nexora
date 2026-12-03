using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Nexora.Mobile.Models;
using SQLite;

namespace Nexora.Mobile.Services;

/// <summary>Erro devolvido pela API, já com a mensagem para o usuário.</summary>
public class ApiException : Exception
{
    public ApiException(string mensagem, HttpStatusCode status) : base(mensagem) => Status = status;
    public HttpStatusCode Status { get; }
}

/// <summary>Sessão do usuário: token JWT guardado no armazenamento seguro do aparelho.</summary>
public class SessaoService
{
    private const string ChaveToken = "nexora_token";
    private const string ChaveUsuario = "nexora_usuario";

    public UsuarioDto? Usuario { get; private set; }
    public string? Token { get; private set; }
    public bool Logado => !string.IsNullOrEmpty(Token) && Usuario is not null;

    public async Task CarregarAsync()
    {
        Token = await SecureStorage.Default.GetAsync(ChaveToken);
        var json = Preferences.Default.Get(ChaveUsuario, string.Empty);
        Usuario = string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<UsuarioDto>(json);
    }

    public async Task SalvarAsync(AuthResponse resposta)
    {
        Token = resposta.Token;
        Usuario = resposta.Usuario;
        await SecureStorage.Default.SetAsync(ChaveToken, resposta.Token);
        Preferences.Default.Set(ChaveUsuario, JsonSerializer.Serialize(resposta.Usuario));
    }

    public void Sair()
    {
        Token = null;
        Usuario = null;
        SecureStorage.Default.Remove(ChaveToken);
        Preferences.Default.Remove(ChaveUsuario);
    }
}

/// <summary>Cliente HTTP da API REST da Nexora.</summary>
public class ApiClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly SessaoService _sessao;

    public ApiClient(SessaoService sessao)
    {
        _sessao = sessao;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
    }

    public Task<AuthResponse> LoginAsync(string email, string senha)
        => EnviarAsync<AuthResponse>(HttpMethod.Post, "/api/auth/login", new LoginRequest(email, senha));

    public Task<SyncResponse> SincronizarAsync(DateTime? desde)
        => EnviarAsync<SyncResponse>(HttpMethod.Get,
            desde is null ? "/api/sync" : $"/api/sync?desde={Uri.EscapeDataString(desde.Value.ToString("O"))}");

    public Task<List<SyncProgressoItemResultado>> EnviarProgressoAsync(List<ConcluirAulaRequest> itens)
        => EnviarAsync<List<SyncProgressoItemResultado>>(HttpMethod.Post, "/api/sync/progresso", new SyncProgressoRequest(itens));

    public Task<MatriculaDto> MatricularAsync(int cursoId, string metodo)
        => EnviarAsync<MatriculaDto>(HttpMethod.Post, "/api/matriculas", new MatricularRequest(cursoId, metodo));

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string caminho, object? corpo = null)
    {
        using var requisicao = new HttpRequestMessage(metodo, Configuracao.ApiUrl + caminho);
        if (_sessao.Token is not null)
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _sessao.Token);
        if (corpo is not null)
            requisicao.Content = JsonContent.Create(corpo, options: Json);

        HttpResponseMessage resposta;
        try
        {
            resposta = await _http.SendAsync(requisicao);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new ApiException("Não foi possível falar com o servidor. Verifique a internet.", HttpStatusCode.ServiceUnavailable);
        }

        using (resposta)
        {
            if (resposta.IsSuccessStatusCode)
                return (await resposta.Content.ReadFromJsonAsync<T>(Json))!;

            if (resposta.StatusCode == HttpStatusCode.Unauthorized)
                throw new ApiException("Sua sessão expirou. Entre novamente.", resposta.StatusCode);

            string mensagem = "Não foi possível concluir a operação.";
            try
            {
                var problema = await resposta.Content.ReadFromJsonAsync<JsonElement>(Json);
                if (problema.TryGetProperty("title", out var titulo) && titulo.GetString() is { Length: > 0 } t)
                    mensagem = t;
            }
            catch (JsonException) { }
            throw new ApiException(mensagem, resposta.StatusCode);
        }
    }
}

/// <summary>
/// Banco local SQLite: guarda cursos, matrículas e aulas concluídas
/// para o app funcionar sem internet.
/// </summary>
public class BancoLocal
{
    private SQLiteAsyncConnection? _conexao;

    private async Task<SQLiteAsyncConnection> ConexaoAsync()
    {
        if (_conexao is not null) return _conexao;
        var caminho = Path.Combine(FileSystem.AppDataDirectory, "nexora.db3");
        _conexao = new SQLiteAsyncConnection(caminho,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);
        await _conexao.CreateTableAsync<CursoLocal>();
        await _conexao.CreateTableAsync<MatriculaLocal>();
        await _conexao.CreateTableAsync<AulaConcluidaLocal>();
        await _conexao.CreateTableAsync<MetaLocal>();
        return _conexao;
    }

    public async Task<List<CursoLocal>> CursosAsync(string? busca = null)
    {
        var db = await ConexaoAsync();
        var cursos = await db.Table<CursoLocal>().Where(c => c.Status == "Publicado").ToListAsync();
        if (string.IsNullOrWhiteSpace(busca)) return cursos.OrderByDescending(c => c.TotalAlunos).ToList();
        return cursos.Where(c => c.Titulo.Contains(busca, StringComparison.OrdinalIgnoreCase)
                                 || c.Categoria.Contains(busca, StringComparison.OrdinalIgnoreCase))
                     .OrderByDescending(c => c.TotalAlunos).ToList();
    }

    public async Task<CursoLocal?> CursoAsync(int id)
        => await (await ConexaoAsync()).FindAsync<CursoLocal>(id);

    public async Task<List<MatriculaLocal>> MatriculasAsync()
        => await (await ConexaoAsync()).Table<MatriculaLocal>().ToListAsync();

    public async Task<MatriculaLocal?> MatriculaDoCursoAsync(int cursoId)
        => await (await ConexaoAsync()).Table<MatriculaLocal>().Where(m => m.CursoId == cursoId).FirstOrDefaultAsync();

    public async Task<HashSet<int>> AulasConcluidasAsync(int cursoId)
    {
        var lista = await (await ConexaoAsync()).Table<AulaConcluidaLocal>().Where(a => a.CursoId == cursoId).ToListAsync();
        return lista.Select(a => a.AulaId).ToHashSet();
    }

    public async Task<List<AulaConcluidaLocal>> PendentesAsync()
        => await (await ConexaoAsync()).Table<AulaConcluidaLocal>().Where(a => a.Pendente == true).ToListAsync();

    /// <summary>Marca a aula como concluída no aparelho e recalcula o progresso local.</summary>
    public async Task<byte> ConcluirAulaLocalAsync(int cursoId, int aulaId, int totalAulas)
    {
        var db = await ConexaoAsync();
        var chave = AulaConcluidaLocal.MontarChave(cursoId, aulaId);
        if (await db.FindAsync<AulaConcluidaLocal>(chave) is null)
            await db.InsertAsync(new AulaConcluidaLocal
            {
                Chave = chave, CursoId = cursoId, AulaId = aulaId, Pendente = true, ConcluidaEm = DateTime.UtcNow
            });

        var feitas = await db.Table<AulaConcluidaLocal>().Where(a => a.CursoId == cursoId).CountAsync();
        // Mesmo cálculo do banco: 100% só com todas as aulas concluídas.
        var progresso = totalAulas <= 0 ? (byte)0
            : feitas >= totalAulas ? (byte)100
            : (byte)Math.Min(99, Math.Round(100.0 * feitas / totalAulas, MidpointRounding.AwayFromZero));

        var matricula = await MatriculaDoCursoAsync(cursoId);
        if (matricula is not null)
        {
            matricula.Progresso = progresso;
            await db.UpdateAsync(matricula);
        }
        return progresso;
    }

    public async Task MarcarEnviadaAsync(int aulaId)
    {
        var db = await ConexaoAsync();
        var item = await db.Table<AulaConcluidaLocal>().Where(a => a.AulaId == aulaId && a.Pendente == true).FirstOrDefaultAsync();
        if (item is null) return;
        item.Pendente = false;
        await db.UpdateAsync(item);
    }

    public async Task GravarSincronizacaoAsync(SyncResponse dados, bool completa)
    {
        var db = await ConexaoAsync();
        await db.RunInTransactionAsync(t =>
        {
            if (completa)
            {
                // Primeira sincronização: começa do zero, mas preserva o que ainda não foi enviado.
                t.DeleteAll<CursoLocal>();
                t.DeleteAll<MatriculaLocal>();
                t.Execute("DELETE FROM AulasConcluidas WHERE Pendente = 0");
            }

            foreach (var c in dados.Cursos)
                t.InsertOrReplace(new CursoLocal
                {
                    Id = c.Id, Titulo = c.Titulo, Descricao = c.Descricao, Nivel = c.Nivel, Preco = c.Preco,
                    Miniatura = c.Miniatura, Categoria = c.Categoria, ProfessorNome = c.ProfessorNome,
                    CargaHoraria = c.CargaHoraria, AvaliacaoMedia = c.AvaliacaoMedia, TotalAulas = c.TotalAulas,
                    TotalAlunos = c.TotalAlunos, Status = c.Status,
                    AulasJson = JsonSerializer.Serialize(c.Aulas)
                });

            foreach (var m in dados.Matriculas)
                t.InsertOrReplace(new MatriculaLocal
                {
                    Id = m.Id, CursoId = m.CursoId, Curso = m.Curso, Miniatura = m.Miniatura,
                    Progresso = m.Progresso, CertificadoCodigo = m.CertificadoCodigo
                });

            foreach (var a in dados.AulasConcluidas)
            {
                var chave = AulaConcluidaLocal.MontarChave(a.CursoId, a.AulaId);
                if (t.Find<AulaConcluidaLocal>(chave) is null)
                    t.Insert(new AulaConcluidaLocal { Chave = chave, CursoId = a.CursoId, AulaId = a.AulaId, Pendente = false, ConcluidaEm = DateTime.UtcNow });
            }

            t.InsertOrReplace(new MetaLocal { Chave = "ultima_sync", Valor = dados.ServidorEm.ToString("O") });
        });
    }

    public async Task<DateTime?> UltimaSincronizacaoAsync()
    {
        var meta = await (await ConexaoAsync()).FindAsync<MetaLocal>("ultima_sync");
        return meta is not null && DateTime.TryParse(meta.Valor, null, System.Globalization.DateTimeStyles.RoundtripKind, out var data)
            ? data
            : null;
    }

    public async Task LimparAsync()
    {
        var db = await ConexaoAsync();
        await db.DeleteAllAsync<CursoLocal>();
        await db.DeleteAllAsync<MatriculaLocal>();
        await db.DeleteAllAsync<AulaConcluidaLocal>();
        await db.DeleteAllAsync<MetaLocal>();
    }
}

/// <summary>
/// Sincronização em duas etapas: (1) envia as aulas concluídas sem
/// internet; (2) baixa o que mudou no servidor desde a última vez.
/// </summary>
public class SyncService
{
    private readonly ApiClient _api;
    private readonly BancoLocal _banco;
    private readonly SemaphoreSlim _trava = new(1, 1);

    public SyncService(ApiClient api, BancoLocal banco)
    {
        _api = api;
        _banco = banco;
    }

    public static bool TemInternet => Connectivity.Current.NetworkAccess == NetworkAccess.Internet;

    /// <returns>true se sincronizou; false se estava sem internet.</returns>
    public async Task<bool> SincronizarAsync()
    {
        if (!TemInternet) return false;
        if (!await _trava.WaitAsync(0)) return true; // já existe uma sincronização em andamento

        try
        {
            var pendentes = await _banco.PendentesAsync();
            if (pendentes.Count > 0)
            {
                var itens = pendentes.Select(p => new ConcluirAulaRequest(p.AulaId, p.ConcluidaEm)).ToList();
                var resultados = await _api.EnviarProgressoAsync(itens);
                foreach (var r in resultados.Where(r => r.Sucesso))
                    await _banco.MarcarEnviadaAsync(r.AulaId);
            }

            var desde = await _banco.UltimaSincronizacaoAsync();
            var dados = await _api.SincronizarAsync(desde);
            await _banco.GravarSincronizacaoAsync(dados, completa: desde is null);
            return true;
        }
        finally
        {
            _trava.Release();
        }
    }
}
