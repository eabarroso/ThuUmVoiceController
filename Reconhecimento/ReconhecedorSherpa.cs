using System.Collections.Concurrent;
using SherpaOnnx;

namespace ThuUmVoiceController.Reconhecimento;

/// <summary>
/// Reconhecimento contínuo com sherpa-onnx (streaming). Recebe blocos mono 16 kHz em uma fila
/// e, a cada fim de fala detectado pelo próprio motor, dispara <see cref="FalaReconhecida"/> com o texto.
/// O processamento roda em uma thread própria, para não travar a captura do microfone.
/// </summary>
public sealed class ReconhecedorSherpa : IReconhecedor
{
    private const int TaxaAmostragem = 16000;

    private readonly OnlineRecognizer _reconhecedor;
    private readonly OnlineStream _stream;
    private readonly BlockingCollection<float[]> _fila = new(boundedCapacity: 200);
    private readonly Thread _thread;

    /// <summary>Texto reconhecido ao fim de uma fala. Disparado na thread do reconhecedor.</summary>
    public event EventHandler<string>? FalaReconhecida;

    public string Nome => "sherpa-onnx (streaming, inglês)";

    /// <summary>Não usado: o sherpa detecta o fim da fala pelo próprio modelo, não pelo nível.</summary>
    public double LimiarDb { get; set; } = -40;

    public ReconhecedorSherpa(ConfigSherpa config)
    {
        var arquivos = new[] { config.Encoder, config.Decoder, config.Joiner, config.Tokens };
        foreach (string arquivo in arquivos)
        {
            string caminho = config.Resolver(arquivo);
            if (!File.Exists(caminho))
            {
                throw new FileNotFoundException("Arquivo do modelo não encontrado. Confira config/sherpa.json.", caminho);
            }
        }

        string bpe = config.Resolver(config.BpeModel);
        bool temBpe = File.Exists(bpe);

        var modelo = new OnlineRecognizerConfig
        {
            FeatConfig = new FeatureConfig { SampleRate = TaxaAmostragem, FeatureDim = 80 },
            DecodingMethod = "greedy_search",
            MaxActivePaths = 4,
            EnableEndpoint = 1,
            Rule1MinTrailingSilence = config.SilencioLongoMs / 1000f,
            Rule2MinTrailingSilence = config.SilencioFimFraseMs / 1000f,
            Rule3MinUtteranceLength = 20f,
            HotwordsFile = "",
            RuleFsts = "",
            RuleFars = "",
            HotwordsBuf = "",
            ModelConfig = new OnlineModelConfig
            {
                Transducer = new OnlineTransducerModelConfig
                {
                    Encoder = config.Resolver(config.Encoder),
                    Decoder = config.Resolver(config.Decoder),
                    Joiner = config.Resolver(config.Joiner),
                },
                Tokens = config.Resolver(config.Tokens),
                NumThreads = 2,
                Provider = "cpu",
                Debug = 0,
                ModelType = "",
                ModelingUnit = temBpe ? "bpe" : "",
                BpeVocab = temBpe ? bpe : "",
                TokensBuf = "",
            },
        };

        _reconhecedor = new OnlineRecognizer(modelo);
        _stream = _reconhecedor.CreateStream();

        _thread = new Thread(Processar) { IsBackground = true, Name = "sherpa-reconhecedor" };
        _thread.Start();
    }

    /// <summary>Coloca um bloco na fila. Se a fila estiver cheia, descarta o bloco para não travar a captura.</summary>
    public void Enfileirar(float[] amostras) => _fila.TryAdd(amostras);

    private void Processar()
    {
        foreach (float[] amostras in _fila.GetConsumingEnumerable())
        {
            _stream.AcceptWaveform(TaxaAmostragem, amostras);
            while (_reconhecedor.IsReady(_stream))
            {
                _reconhecedor.Decode(_stream);
            }

            if (!_reconhecedor.IsEndpoint(_stream))
            {
                continue;
            }

            string texto = _reconhecedor.GetResult(_stream).Text?.Trim() ?? "";
            _reconhecedor.Reset(_stream);

            if (texto.Length > 0)
            {
                FalaReconhecida?.Invoke(this, texto);
            }
        }
    }

    public void Dispose()
    {
        _fila.CompleteAdding();
        _thread.Join(2000);
        _stream.Dispose();
        _reconhecedor.Dispose();
        _fila.Dispose();
    }
}
