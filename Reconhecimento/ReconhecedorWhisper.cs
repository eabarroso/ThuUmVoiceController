using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Whisper.net;

namespace ThuUmVoiceController.Reconhecimento;

/// <summary>
/// Reconhecimento com Whisper (whisper.cpp via Whisper.net). O Whisper não é streaming:
/// aqui o áudio é separado em trechos pelo nível (limiar de sensibilidade) e silêncio,
/// e cada trecho é enviado ao Whisper em uma thread de fundo.
/// </summary>
public sealed class ReconhecedorWhisper : IReconhecedor
{
    private const int TaxaAmostragem = 16000;

    private static readonly Regex MarcacoesNaoFala = new(@"\[[^\]]*\]|\([^\)]*\)", RegexOptions.Compiled);

    private readonly WhisperFactory _fabrica;
    private readonly WhisperProcessor _processador;
    private readonly List<Whisper.net.SegmentData> _segmentos = new();
    private readonly ConfigWhisper _config;
    private readonly BlockingCollection<float[]> _filaTrechos = new(boundedCapacity: 20);
    private readonly Thread _thread;

    // Estado da segmentação: usado só pela thread de captura.
    private readonly List<float> _trecho = new();
    private bool _emFala;
    private int _silencioAmostras;

    private volatile float _limiarDb = -40;

    public ReconhecedorWhisper(ConfigWhisper config)
    {
        _config = config;
        string caminho = config.CaminhoAbsoluto();
        if (!File.Exists(caminho))
        {
            throw new FileNotFoundException("Modelo Whisper não encontrado. Confira config/whisper.json.", caminho);
        }

        _fabrica = WhisperFactory.FromPath(caminho);
        var construtor = _fabrica.CreateBuilder().WithLanguage(config.Idioma);
        if (!string.IsNullOrWhiteSpace(config.Prompt))
        {
            construtor = construtor.WithPrompt(config.Prompt);
        }

        _processador = construtor
            .WithBeamSearchSamplingStrategy(b => b.WithBeamSize(config.FeixeBusca))
            .WithSegmentEventHandler(s => _segmentos.Add(s))
            .Build();

        _thread = new Thread(Processar) { IsBackground = true, Name = "whisper-reconhecedor" };
        _thread.Start();
    }

    public string Nome => "Whisper (base, inglês)";

    public event EventHandler<string>? FalaReconhecida;

    public double LimiarDb
    {
        get => _limiarDb;
        set => _limiarDb = (float)value;
    }

    /// <summary>Separa a fala do silêncio pelo nível do bloco. Fecha o trecho com silêncio ou ao atingir o máximo.</summary>
    public void Enfileirar(float[] amostras)
    {
        if (amostras.Length == 0)
        {
            return;
        }

        double soma = 0;
        foreach (float a in amostras)
        {
            soma += a * a;
        }
        double db = 10 * Math.Log10(Math.Max(soma / amostras.Length, 1e-12));
        bool temFala = db >= _limiarDb;

        if (temFala)
        {
            _emFala = true;
            _silencioAmostras = 0;
        }

        if (!_emFala)
        {
            return;
        }

        _trecho.AddRange(amostras);
        if (!temFala)
        {
            _silencioAmostras += amostras.Length;
        }

        bool silencioLongo = _silencioAmostras >= _config.SilencioMs * TaxaAmostragem / 1000;
        bool muitoLongo = _trecho.Count >= _config.MaximoSegundos * TaxaAmostragem;
        if (silencioLongo || muitoLongo)
        {
            FecharTrecho();
        }
    }

    private void FecharTrecho()
    {
        if (_trecho.Count >= _config.MinimoMs * TaxaAmostragem / 1000)
        {
            _filaTrechos.TryAdd(_trecho.ToArray());
        }

        _trecho.Clear();
        _emFala = false;
        _silencioAmostras = 0;
    }

    private void Processar()
    {
        foreach (float[] trecho in _filaTrechos.GetConsumingEnumerable())
        {
            _segmentos.Clear();
            _processador.Process(trecho);

            string texto = string.Concat(_segmentos.Select(s => s.Text)).Trim();
            texto = MarcacoesNaoFala.Replace(texto, "").Trim();

            if (texto.Length > 0)
            {
                FalaReconhecida?.Invoke(this, texto);
            }
        }
    }

    public void Dispose()
    {
        _filaTrechos.CompleteAdding();
        _thread.Join(5000);
        _processador.Dispose();
        _fabrica.Dispose();
        _filaTrechos.Dispose();
    }
}
