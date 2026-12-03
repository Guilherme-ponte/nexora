using System.Globalization;

namespace Nexora.Mobile;

/// <summary>Configurações e pequenos utilitários de apresentação.</summary>
public static class Configuracao
{
    public static readonly CultureInfo Cultura = new("pt-BR");

    /// <summary>
    /// Endereço da API. No emulador Android, 10.0.2.2 é o "localhost" do
    /// computador. Pode ser trocado na tela de login (fica salvo no aparelho).
    /// </summary>
    public static string ApiUrlPadrao =>
        DeviceInfo.Platform == DevicePlatform.Android ? "http://10.0.2.2:5080" : "http://localhost:5080";

    public static string ApiUrl
    {
        get => Preferences.Default.Get("api_url", ApiUrlPadrao);
        set => Preferences.Default.Set("api_url", value.TrimEnd('/'));
    }

    public static string EmojiDaMiniatura(string miniatura) => miniatura switch
    {
        "js" => "⚡",
        "react" => "⚛️",
        "python" => "🐍",
        "design" => "🎨",
        "node" => "🟢",
        "sql" => "🗄️",
        _ => "📘"
    };

    public static Color CorDaMiniatura(string miniatura) => miniatura switch
    {
        "js" => Color.FromArgb("#F7DF1E"),
        "react" => Color.FromArgb("#61DAFB"),
        "python" => Color.FromArgb("#306998"),
        "design" => Color.FromArgb("#A855F7"),
        "node" => Color.FromArgb("#339933"),
        "sql" => Color.FromArgb("#00758F"),
        _ => Color.FromArgb("#6D28D9")
    };

    public static string NomeDoTipo(string tipo) => tipo switch
    {
        "Projeto" => "Projeto",
        "Quiz" => "Quiz",
        "Texto" => "Leitura",
        _ => "Vídeo"
    };
}
