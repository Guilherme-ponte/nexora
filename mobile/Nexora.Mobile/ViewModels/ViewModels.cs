using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nexora.Mobile.Models;
using Nexora.Mobile.Services;

namespace Nexora.Mobile.ViewModels;

/// <summary>Base de todas as telas: estado de carregamento e mensagens.</summary>
public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private string? _aviso;

    protected static Task AlertaAsync(string titulo, string mensagem)
        => Shell.Current.DisplayAlert(titulo, mensagem, "OK");

    /// <summary>Executa uma ação mostrando o indicador de carregamento e tratando erros da API.</summary>
    protected async Task ExecutarAsync(Func<Task> acao)
    {
        if (Ocupado) return;
        try
        {
            Ocupado = true;
            await acao();
        }
        catch (ApiException ex)
        {
            await AlertaAsync("Nexora", ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}

public partial class LoginViewModel : BaseViewModel
{
    private readonly ApiClient _api;
    private readonly SessaoService _sessao;
    private readonly SyncService _sync;

    public LoginViewModel(ApiClient api, SessaoService sessao, SyncService sync)
    {
        _api = api;
        _sessao = sessao;
        _sync = sync;
        _servidor = Configuracao.ApiUrl;
    }

    [ObservableProperty] private string _email = "student@nexora.com";
    [ObservableProperty] private string _senha = string.Empty;
    [ObservableProperty] private string _servidor;
    [ObservableProperty] private bool _mostrarServidor;

    [RelayCommand]
    private void AlternarServidor() => MostrarServidor = !MostrarServidor;

    [RelayCommand]
    private Task EntrarAsync() => ExecutarAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Senha))
        {
            await AlertaAsync("Nexora", "Preencha e-mail e senha.");
            return;
        }

        Configuracao.ApiUrl = Servidor;
        var resposta = await _api.LoginAsync(Email.Trim(), Senha);
        if (resposta.Usuario.Papel != "Aluno")
        {
            await AlertaAsync("Nexora", "O aplicativo é para alunos. Professores e administradores usam o painel web.");
            return;
        }

        await _sessao.SalvarAsync(resposta);
        Senha = string.Empty;
        await _sync.SincronizarAsync();
        await Shell.Current.GoToAsync("//catalogo");
    });
}

public partial class CatalogoViewModel : BaseViewModel
{
    private readonly BancoLocal _banco;
    private readonly SyncService _sync;

    public CatalogoViewModel(BancoLocal banco, SyncService sync)
    {
        _banco = banco;
        _sync = sync;
    }

    public ObservableCollection<CursoLocal> Cursos { get; } = new();

    [ObservableProperty] private string _busca = string.Empty;
    [ObservableProperty] private bool _atualizando;

    partial void OnBuscaChanged(string value) => _ = MostrarAsync();

    [RelayCommand]
    private async Task CarregarAsync()
    {
        await MostrarAsync();                       // primeiro o que já está no aparelho
        try
        {
            if (await _sync.SincronizarAsync()) await MostrarAsync();
            else Aviso = "Sem internet: mostrando os cursos salvos no aparelho.";
        }
        catch (ApiException ex)
        {
            Aviso = ex.Message;
        }
        finally
        {
            Atualizando = false;
        }
    }

    [RelayCommand]
    private Task AbrirAsync(CursoLocal? curso)
        => curso is null ? Task.CompletedTask : Shell.Current.GoToAsync($"curso?id={curso.Id}");

    private async Task MostrarAsync()
    {
        var lista = await _banco.CursosAsync(Busca);
        Cursos.Clear();
        foreach (var c in lista) Cursos.Add(c);
        if (lista.Count > 0) Aviso = null;
    }
}

public partial class CursoViewModel : BaseViewModel, IQueryAttributable
{
    private readonly BancoLocal _banco;
    private readonly ApiClient _api;
    private readonly SyncService _sync;
    private int _cursoId;

    public CursoViewModel(BancoLocal banco, ApiClient api, SyncService sync)
    {
        _banco = banco;
        _api = api;
        _sync = sync;
    }

    [ObservableProperty] private CursoLocal? _curso;
    [ObservableProperty] private bool _matriculado;
    [ObservableProperty] private string _textoBotao = "Comprar curso";

    public ObservableCollection<AulaDto> Aulas { get; } = new();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var valor) && int.TryParse(valor?.ToString(), out var id))
        {
            _cursoId = id;
            _ = CarregarAsync();
        }
    }

    private async Task CarregarAsync()
    {
        Curso = await _banco.CursoAsync(_cursoId);
        Aulas.Clear();
        if (Curso is not null)
            foreach (var a in JsonSerializer.Deserialize<List<AulaDto>>(Curso.AulasJson) ?? new())
                Aulas.Add(a);

        Matriculado = await _banco.MatriculaDoCursoAsync(_cursoId) is not null;
        TextoBotao = Matriculado ? "Continuar curso" : $"Comprar por {Curso?.PrecoTexto}";
    }

    [RelayCommand]
    private Task AcaoPrincipalAsync() => ExecutarAsync(async () =>
    {
        if (!Matriculado)
        {
            if (!SyncService.TemInternet)
            {
                await AlertaAsync("Sem internet", "A compra precisa de internet. Tente de novo quando estiver conectado.");
                return;
            }

            var confirmar = await Shell.Current.DisplayAlert("Confirmar compra",
                $"Comprar \"{Curso?.Titulo}\" por {Curso?.PrecoTexto} no Pix?", "Comprar", "Cancelar");
            if (!confirmar) return;

            await _api.MatricularAsync(_cursoId, "Pix");
            await _sync.SincronizarAsync();
            await CarregarAsync();
            await AlertaAsync("Matrícula feita!", "O curso já está em Meus cursos.");
        }

        await Shell.Current.GoToAsync($"aula?cursoId={_cursoId}");
    });
}

public partial class MeusCursosViewModel : BaseViewModel
{
    private readonly BancoLocal _banco;
    private readonly SyncService _sync;

    public MeusCursosViewModel(BancoLocal banco, SyncService sync)
    {
        _banco = banco;
        _sync = sync;
    }

    public ObservableCollection<MatriculaLocal> Matriculas { get; } = new();

    [ObservableProperty] private bool _vazio;
    [ObservableProperty] private bool _atualizando;

    [RelayCommand]
    private async Task CarregarAsync()
    {
        await MostrarAsync();
        try
        {
            if (await _sync.SincronizarAsync()) await MostrarAsync();
        }
        catch (ApiException ex)
        {
            Aviso = ex.Message;
        }
        finally
        {
            Atualizando = false;
        }
    }

    [RelayCommand]
    private Task AbrirAsync(MatriculaLocal? matricula)
        => matricula is null ? Task.CompletedTask : Shell.Current.GoToAsync($"aula?cursoId={matricula.CursoId}");

    private async Task MostrarAsync()
    {
        var lista = await _banco.MatriculasAsync();
        Matriculas.Clear();
        foreach (var m in lista.OrderBy(m => m.Progresso == 100).ThenByDescending(m => m.Progresso)) Matriculas.Add(m);
        Vazio = lista.Count == 0;
    }
}

public partial class AulaViewModel : BaseViewModel, IQueryAttributable
{
    private readonly BancoLocal _banco;
    private readonly SyncService _sync;
    private int _cursoId;

    public AulaViewModel(BancoLocal banco, SyncService sync)
    {
        _banco = banco;
        _sync = sync;
    }

    public ObservableCollection<AulaItem> Aulas { get; } = new();

    [ObservableProperty] private string _tituloCurso = string.Empty;
    [ObservableProperty] private AulaItem? _aulaAtual;
    [ObservableProperty] private double _progresso;
    [ObservableProperty] private string _progressoTexto = "0%";
    [ObservableProperty] private bool _aulaAtualConcluida;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("cursoId", out var valor) && int.TryParse(valor?.ToString(), out var id))
        {
            _cursoId = id;
            _ = CarregarAsync();
        }
    }

    private async Task CarregarAsync(int? aulaId = null)
    {
        var curso = await _banco.CursoAsync(_cursoId);
        if (curso is null) return;

        TituloCurso = curso.Titulo;
        var concluidas = await _banco.AulasConcluidasAsync(_cursoId);
        var aulas = JsonSerializer.Deserialize<List<AulaDto>>(curso.AulasJson) ?? new();

        // Abre a aula pedida ou a primeira ainda não concluída.
        var alvo = aulaId ?? aulas.FirstOrDefault(a => !concluidas.Contains(a.Id))?.Id ?? aulas.FirstOrDefault()?.Id;

        Aulas.Clear();
        foreach (var a in aulas.OrderBy(a => a.Ordem))
            Aulas.Add(new AulaItem { Aula = a, Concluida = concluidas.Contains(a.Id), Atual = a.Id == alvo });

        AulaAtual = Aulas.FirstOrDefault(a => a.Atual);
        AulaAtualConcluida = AulaAtual?.Concluida ?? false;
        AtualizarProgresso(concluidas.Count, aulas.Count);
    }

    private void AtualizarProgresso(int feitas, int total)
    {
        // Mesmo cálculo do banco: 100% só com todas as aulas concluídas.
        var valor = total == 0 ? 0
            : feitas >= total ? 100
            : Math.Min(99, Math.Round(100.0 * feitas / total, MidpointRounding.AwayFromZero));
        Progresso = valor / 100.0;
        ProgressoTexto = $"{valor}% concluído";
    }

    [RelayCommand]
    private Task SelecionarAsync(AulaItem? item)
        => item is null ? Task.CompletedTask : CarregarAsync(item.Aula.Id);

    /// <summary>
    /// Conclui a aula no aparelho primeiro (funciona sem internet) e
    /// depois tenta enviar para a API.
    /// </summary>
    [RelayCommand]
    private Task ConcluirAsync() => ExecutarAsync(async () =>
    {
        if (AulaAtual is null) return;

        var progresso = await _banco.ConcluirAulaLocalAsync(_cursoId, AulaAtual.Aula.Id, Aulas.Count);

        try
        {
            var sincronizou = await _sync.SincronizarAsync();
            if (!sincronizou)
                await AlertaAsync("Salvo no aparelho", "Você está sem internet. O progresso será enviado quando a conexão voltar.");
        }
        catch (ApiException)
        {
            // Continua pendente no aparelho; será enviado na próxima sincronização.
        }

        if (progresso == 100)
            await AlertaAsync("Parabéns! 🎉", "Você concluiu o curso. O certificado aparece em Meus cursos.");

        var proxima = Aulas.FirstOrDefault(a => a.Aula.Ordem > AulaAtual.Aula.Ordem);
        await CarregarAsync(proxima?.Aula.Id ?? AulaAtual.Aula.Id);
    });
}

public partial class PerfilViewModel : BaseViewModel
{
    private readonly SessaoService _sessao;
    private readonly BancoLocal _banco;
    private readonly SyncService _sync;

    public PerfilViewModel(SessaoService sessao, BancoLocal banco, SyncService sync)
    {
        _sessao = sessao;
        _banco = banco;
        _sync = sync;
    }

    [ObservableProperty] private string _nome = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _iniciais = string.Empty;
    [ObservableProperty] private string _situacao = string.Empty;

    [RelayCommand]
    private async Task CarregarAsync()
    {
        Nome = _sessao.Usuario?.Nome ?? string.Empty;
        Email = _sessao.Usuario?.Email ?? string.Empty;
        Iniciais = string.Concat(Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => p[0])).ToUpperInvariant();
        await AtualizarSituacaoAsync();
    }

    [RelayCommand]
    private Task SincronizarAsync() => ExecutarAsync(async () =>
    {
        var ok = await _sync.SincronizarAsync();
        if (!ok) await AlertaAsync("Sem internet", "Conecte-se para sincronizar.");
        await AtualizarSituacaoAsync();
    });

    [RelayCommand]
    private async Task SairAsync()
    {
        var pendentes = (await _banco.PendentesAsync()).Count;
        if (pendentes > 0 && !await Shell.Current.DisplayAlert("Sair",
                $"Há {pendentes} aula(s) concluída(s) ainda não enviada(s). Se sair agora, elas serão perdidas.", "Sair mesmo assim", "Cancelar"))
            return;

        _sessao.Sair();
        await _banco.LimparAsync();
        await Shell.Current.GoToAsync("//login");
    }

    private async Task AtualizarSituacaoAsync()
    {
        var pendentes = (await _banco.PendentesAsync()).Count;
        var ultima = await _banco.UltimaSincronizacaoAsync();
        var quando = ultima is null ? "nunca" : ultima.Value.ToLocalTime().ToString("dd/MM 'às' HH:mm", Configuracao.Cultura);
        Situacao = pendentes == 0
            ? $"Tudo sincronizado. Última sincronização: {quando}."
            : $"{pendentes} aula(s) aguardando envio. Última sincronização: {quando}.";
    }
}
