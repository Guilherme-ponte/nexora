using Nexora.Mobile.Services;

namespace Nexora.Mobile;

public partial class App : Application
{
    private readonly SessaoService _sessao;

    public App(SessaoService sessao, AppShell shell)
    {
        InitializeComponent();
        _sessao = sessao;
        MainPage = shell;
    }

    /// <summary>Quem já entrou antes vai direto para o catálogo, mesmo sem internet.</summary>
    protected override async void OnStart()
    {
        base.OnStart();
        await _sessao.CarregarAsync();
        if (_sessao.Logado)
            await Shell.Current.GoToAsync("//catalogo");
    }
}
