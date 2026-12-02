using Nexora.Mobile.Views;

namespace Nexora.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        // Telas abertas por cima das abas
        Routing.RegisterRoute("curso", typeof(CursoPage));
        Routing.RegisterRoute("aula", typeof(AulaPage));
    }
}
