using System.IO;

namespace ThuUmVoiceController.Configuracao;

/// <summary>
/// Últimos ajustes da tela. Valores padrão = configuração escolhida pelo usuário.
/// Gravados em config\UserConfig.json, ao lado do executável, ao fechar o programa.
/// </summary>
public sealed class AjustesUsuario
{
    /// <summary>0 = sherpa-onnx, 1 = Whisper.</summary>
    public int Motor { get; set; } = 1;

    /// <summary>0 = WaveInEvent (MME), 1 = WasapiCapture (WASAPI).</summary>
    public int Api { get; set; } = 1;

    /// <summary>Nome do microfone escolhido. Se não existir na lista, usa o primeiro.</summary>
    public string? Microfone { get; set; } = "Microfone Headset (3- USB Audio Device)";

    /// <summary>Ganho em dB.</summary>
    public int Ganho { get; set; } = 7;

    /// <summary>Sensibilidade em %.</summary>
    public int Sensibilidade { get; set; } = 90;

    /// <summary>Filtros de frequência: passa-baixa (anti-chiado) e passa-alta (zumbido), controlados juntos.</summary>
    public bool FiltroPassaBaixa { get; set; } = true;

    /// <summary>Redução de ruído por subtração espectral.</summary>
    public bool ReducaoRuido { get; set; } = true;

    /// <summary>Aprendizagem ligada: quando não entende, oferece ensinar a grafia em um popup. Desligada: só mostra na barra de status.</summary>
    public bool Aprendizagem { get; set; } = true;

    /// <summary>Envia a lista de shouts como dica ao Whisper.</summary>
    public bool DicaVocabulario { get; set; } = true;

    private static string Caminho => Path.Combine(AppContext.BaseDirectory, "config", "UserConfig.json");

    /// <summary>Lê os ajustes salvos. Arquivo ausente ou corrompido: volta aos padrões.</summary>
    public static AjustesUsuario Carregar()
    {
        try
        {
            return ArquivoJson.Ler<AjustesUsuario>(Caminho) ?? new AjustesUsuario();
        }
        catch (Exception)
        {
            return new AjustesUsuario();
        }
    }

    /// <summary>Grava os ajustes. Sem permissão de escrita, apenas não são guardados.</summary>
    public void Salvar()
    {
        try
        {
            ArquivoJson.Gravar(Caminho, this);
        }
        catch (Exception)
        {
            // Sem permissão de escrita: os ajustes apenas não são guardados.
        }
    }
}
