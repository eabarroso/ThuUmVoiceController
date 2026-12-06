using NAudio.Wave;

namespace ThuUmVoiceController.Audio;

/// <summary>
/// Converte blocos do NAudio (qualquer formato: float, PCM 16/24/32, estéreo ou mono, 44,1/48 kHz)
/// em amostras float mono a 16 kHz, no formato que o sherpa-onnx espera.
/// Mantém estado entre blocos para a reamostragem não criar falhas nas emendas.
/// </summary>
public sealed class ConversorAudio
{
    public const int TaxaSaida = 16000;

    private readonly WaveFormat _entrada;
    private readonly double _passo;
    private readonly FiltroBiquad? _antiAliasing;
    private double _posicao;
    private float _ultimo;

    public ConversorAudio(WaveFormat entrada, bool filtroAtivo = true)
    {
        _entrada = entrada;
        _passo = (double)entrada.SampleRate / TaxaSaida;
        _antiAliasing = filtroAtivo ? FiltroBiquad.PassaBaixa(entrada.SampleRate, 7600) : null;
    }

    public float[] Converter(byte[] buffer, int bytes)
    {
        float[] mono = DecodificarMono(buffer, bytes);
        if (mono.Length == 0)
        {
            return mono;
        }

        // Filtro passa-baixa antes de reduzir a taxa, para não entrar chiado de alta frequência (aliasing).
        _antiAliasing?.Processar(mono);

        // Inclui a última amostra do bloco anterior, para a interpolação continuar sem salto.
        var ent = new float[mono.Length + 1];
        ent[0] = _ultimo;
        Array.Copy(mono, 0, ent, 1, mono.Length);

        var saida = new List<float>((int)(mono.Length / _passo) + 2);
        int limite = ent.Length - 1;
        double p = _posicao;
        while (p + 1 <= limite)
        {
            int i = (int)p;
            double f = p - i;
            saida.Add((float)(ent[i] * (1 - f) + ent[i + 1] * f));
            p += _passo;
        }

        _posicao = p - limite;
        _ultimo = ent[limite];
        return saida.ToArray();
    }

    private float[] DecodificarMono(byte[] buffer, int bytes)
    {
        int canais = _entrada.Channels;
        int bytesPorAmostra = _entrada.BitsPerSample / 8;
        int quadros = bytes / (bytesPorAmostra * canais);
        var mono = new float[quadros];

        for (int q = 0; q < quadros; q++)
        {
            float soma = 0;
            for (int c = 0; c < canais; c++)
            {
                soma += LerAmostra(buffer, (q * canais + c) * bytesPorAmostra);
            }
            mono[q] = soma / canais;
        }

        return mono;
    }

    private float LerAmostra(byte[] buffer, int offset)
    {
        if (_entrada.Encoding == WaveFormatEncoding.IeeeFloat && _entrada.BitsPerSample == 32)
        {
            return BitConverter.ToSingle(buffer, offset);
        }

        return _entrada.BitsPerSample switch
        {
            16 => BitConverter.ToInt16(buffer, offset) / 32768f,
            24 => ((buffer[offset + 2] << 24 | buffer[offset + 1] << 16 | buffer[offset] << 8) >> 8) / 8388608f,
            32 => BitConverter.ToInt32(buffer, offset) / 2147483648f,
            _ => 0f,
        };
    }
}
