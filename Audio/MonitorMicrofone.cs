using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace ThuUmVoiceController.Audio;

/// <summary>API de captura do NAudio escolhida pelo usuário.</summary>
public enum ApiCaptura
{
    WaveInEvent,
    Wasapi,
}

/// <summary>Microfone listado no combo. Para WaveInEvent usa <see cref="Indice"/>; para WASAPI usa <see cref="Dispositivo"/>.</summary>
public sealed record Microfone(string Nome, int Indice, MMDevice? Dispositivo)
{
    public override string ToString() => Nome;
}

/// <summary>
/// Captura o microfone escolhido, aplica o ganho e entrega blocos mono a 16 kHz (<see cref="BlocoAudio"/>)
/// para o reconhecedor. Também mede o pico para a barra da tela.
/// </summary>
public sealed class MonitorMicrofone : IDisposable
{
    private const double PisoDb = -60;

    private readonly object _sync = new();
    private IWaveIn? _captura;
    private ConversorAudio? _conversor;
    private float _picoLinear;
    private readonly FiltroBiquad _passaAlta = FiltroBiquad.PassaAlta(ConversorAudio.TaxaSaida, 90);
    private readonly SupressorRuido _supressor = new();
    private volatile bool _reducaoRuido;
    private volatile bool _reiniciarSupressor;

    /// <summary>Ganho em dB aplicado ao sinal antes da medição e do reconhecimento.</summary>
    public double GanhoDb { get; set; }

    /// <summary>Filtro passa-baixa antes da reamostragem. Vale a partir da próxima captação.</summary>
    public bool FiltroPassaBaixa { get; set; } = true;

    /// <summary>Filtro passa-alta (~90 Hz) contra zumbido e vibração. Liga/desliga na hora.</summary>
    public bool PassaAlta { get; set; }

    /// <summary>Redução de ruído por subtração espectral. Liga/desliga na hora; ao ligar, reaprende o ruído de fundo.</summary>
    public bool ReducaoRuido
    {
        get => _reducaoRuido;
        set
        {
            if (value && !_reducaoRuido)
            {
                _reiniciarSupressor = true;
            }
            _reducaoRuido = value;
        }
    }

    /// <summary>Blocos de amostras float mono a 16 kHz, já com ganho. Disparado na thread de captura.</summary>
    public event EventHandler<float[]>? BlocoAudio;

    public bool Ativo => _captura is not null;

    public static List<Microfone> ListarWaveIn()
    {
        var lista = new List<Microfone>();
        for (int i = 0; i < WaveInEvent.DeviceCount; i++)
        {
            lista.Add(new Microfone(WaveInEvent.GetCapabilities(i).ProductName, i, null));
        }
        return lista;
    }

    public static List<Microfone> ListarWasapi()
    {
        var lista = new List<Microfone>();
        using var enumerador = new MMDeviceEnumerator();
        foreach (MMDevice dispositivo in enumerador.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            lista.Add(new Microfone(dispositivo.FriendlyName, -1, dispositivo));
        }
        return lista;
    }

    public void Iniciar(ApiCaptura api, Microfone microfone)
    {
        Parar();

        IWaveIn captura = api == ApiCaptura.Wasapi
            ? new WasapiCapture(microfone.Dispositivo ?? throw new InvalidOperationException("Dispositivo WASAPI ausente."), true, 50)
            : new WaveInEvent
            {
                DeviceNumber = microfone.Indice,
                WaveFormat = new WaveFormat(ConversorAudio.TaxaSaida, 16, 1),
                BufferMilliseconds = 50,
            };

        _conversor = new ConversorAudio(captura.WaveFormat, FiltroPassaBaixa);
        _passaAlta.Reiniciar();
        _reiniciarSupressor = true;
        captura.DataAvailable += AoReceberDados;
        _captura = captura;
        captura.StartRecording();
    }

    public void Parar()
    {
        if (_captura is null)
        {
            return;
        }

        _captura.DataAvailable -= AoReceberDados;
        _captura.StopRecording();
        _captura.Dispose();
        _captura = null;
        _conversor = null;
    }

    /// <summary>Devolve o pico (dBFS, já com ganho) desde a última leitura e zera o pico acumulado.</summary>
    public double LerNivelDb()
    {
        float pico;
        lock (_sync)
        {
            pico = _picoLinear;
            _picoLinear = 0;
        }

        double db = pico <= 0 ? PisoDb : 20 * Math.Log10(pico);
        return Math.Clamp(db, PisoDb, 6);
    }

    private void AoReceberDados(object? sender, WaveInEventArgs e)
    {
        if (_conversor is null)
        {
            return;
        }

        float[] amostras = _conversor.Converter(e.Buffer, e.BytesRecorded);
        if (amostras.Length == 0)
        {
            return;
        }

        if (PassaAlta)
        {
            _passaAlta.Processar(amostras);
        }

        if (_reiniciarSupressor)
        {
            _supressor.Reset();
            _reiniciarSupressor = false;
        }

        if (ReducaoRuido)
        {
            amostras = _supressor.Processar(amostras);
            if (amostras.Length == 0)
            {
                return;
            }
        }

        float ganho = (float)Math.Pow(10, GanhoDb / 20);
        float pico = 0;
        for (int i = 0; i < amostras.Length; i++)
        {
            amostras[i] *= ganho;
            pico = Math.Max(pico, Math.Abs(amostras[i]));
        }

        lock (_sync)
        {
            if (pico > _picoLinear)
            {
                _picoLinear = pico;
            }
        }

        BlocoAudio?.Invoke(this, amostras);
    }

    public void Dispose() => Parar();
}
