using System.IO;
using ThuUmVoiceController.Configuracao;

namespace ThuUmVoiceController.Reconhecimento;

/// <summary>
/// Caminhos do modelo sherpa-onnx. Lidos de config/sherpa.json (copiado para a pasta de saída).
/// Os caminhos dos arquivos são relativos a <see cref="PastaModelo"/>.
/// </summary>
public sealed class ConfigSherpa
{
    public string PastaModelo { get; set; } = "modelos/sherpa-onnx-streaming-zipformer-en-2023-06-26";
    public string Encoder { get; set; } = "encoder-epoch-99-avg-1.int8.onnx";
    public string Decoder { get; set; } = "decoder-epoch-99-avg-1.int8.onnx";
    public string Joiner { get; set; } = "joiner-epoch-99-avg-1.int8.onnx";
    public string Tokens { get; set; } = "tokens.txt";
    public string BpeModel { get; set; } = "bpe.model";

    /// <summary>Silêncio (ms) depois de texto reconhecido para considerar a fala encerrada. Menor = resposta mais rápida.</summary>
    public int SilencioFimFraseMs { get; set; } = 700;

    /// <summary>Silêncio (ms) para encerrar mesmo sem texto reconhecido. Deve ser maior que <see cref="SilencioFimFraseMs"/>.</summary>
    public int SilencioLongoMs { get; set; } = 1500;

    public string Resolver(string arquivo) => Path.Combine(AppContext.BaseDirectory, PastaModelo, arquivo);

    public static ConfigSherpa Carregar() =>
        ArquivoJson.Ler<ConfigSherpa>(Path.Combine(AppContext.BaseDirectory, "config", "sherpa.json"), ArquivoJson.LeituraFlexivel)
        ?? new ConfigSherpa();
}
