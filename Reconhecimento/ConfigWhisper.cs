using System.IO;
using ThuUmVoiceController.Configuracao;

namespace ThuUmVoiceController.Reconhecimento;

/// <summary>Configuração do Whisper, lida de config/whisper.json.</summary>
public sealed class ConfigWhisper
{
    /// <summary>Caminho do modelo ggml (ex.: ggml-base.bin). Pode ser absoluto.</summary>
    public string ModeloCaminho { get; set; } = "modelos/ggml-base.bin";

    public string Idioma { get; set; } = "en";

    public int FeixeBusca { get; set; } = 5;

    /// <summary>Palavras esperadas, usadas como dica ao Whisper. Vazio = sem dica.</summary>
    public string Prompt { get; set; } = "";

    /// <summary>Silêncio (ms) que fecha um trecho de fala.</summary>
    public int SilencioMs { get; set; } = 700;

    /// <summary>Trechos menores que isso (ms) são descartados.</summary>
    public int MinimoMs { get; set; } = 300;

    /// <summary>Trecho máximo (s) antes de forçar o envio ao Whisper.</summary>
    public double MaximoSegundos { get; set; } = 5;

    public string CaminhoAbsoluto()
    {
        return Path.IsPathRooted(ModeloCaminho)
            ? ModeloCaminho
            : Path.Combine(AppContext.BaseDirectory, ModeloCaminho);
    }

    public static ConfigWhisper Carregar() =>
        ArquivoJson.Ler<ConfigWhisper>(Path.Combine(AppContext.BaseDirectory, "config", "whisper.json"), ArquivoJson.LeituraFlexivel)
        ?? new ConfigWhisper();
}
