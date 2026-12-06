namespace ThuUmVoiceController.Audio;

/// <summary>
/// Filtro biquad de 2ª ordem (RBJ), com estado entre blocos. Usado como passa-baixa (anti-chiado)
/// e como passa-alta (corta zumbido e vibração). Trabalha sobre amostras em 16 kHz ou na taxa de entrada.
/// </summary>
public sealed class FiltroBiquad
{
    private const double Q = 0.7071;

    private readonly double _b0, _b1, _b2, _a1, _a2;
    private double _x1, _x2, _y1, _y2;

    private FiltroBiquad(double b0, double b1, double b2, double a1, double a2)
    {
        _b0 = b0;
        _b1 = b1;
        _b2 = b2;
        _a1 = a1;
        _a2 = a2;
    }

    public static FiltroBiquad PassaBaixa(int taxa, double frequencia) => Criar(taxa, frequencia, passaAlta: false);

    public static FiltroBiquad PassaAlta(int taxa, double frequencia) => Criar(taxa, frequencia, passaAlta: true);

    private static FiltroBiquad Criar(int taxa, double frequencia, bool passaAlta)
    {
        double w0 = 2 * Math.PI * frequencia / taxa;
        double alpha = Math.Sin(w0) / (2 * Q);
        double cos = Math.Cos(w0);
        double a0 = 1 + alpha;

        double termo = passaAlta ? 1 + cos : 1 - cos;
        double sinal = passaAlta ? -1 : 1;
        return new FiltroBiquad(
            termo / 2 / a0,
            sinal * termo / a0,
            termo / 2 / a0,
            -2 * cos / a0,
            (1 - alpha) / a0);
    }

    /// <summary>Esquece o estado interno (use ao recomeçar uma captação).</summary>
    public void Reiniciar() => _x1 = _x2 = _y1 = _y2 = 0;

    /// <summary>Filtra o bloco no próprio vetor.</summary>
    public void Processar(float[] amostras)
    {
        for (int i = 0; i < amostras.Length; i++)
        {
            double x = amostras[i];
            double y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            _x2 = _x1;
            _x1 = x;
            _y2 = _y1;
            _y1 = y;
            amostras[i] = (float)y;
        }
    }
}

/// <summary>
/// Redução de ruído por subtração espectral (STFT com sobreposição de 50%).
/// No início mede o ruído de fundo (~0,3 s) e depois reduz, em cada faixa de frequência, a parte que é ruído.
/// Atualiza o piso de ruído nas faixas em que só há ruído, então acompanha ruído constante (ventilador, ar-condicionado).
/// Adiciona um atraso de cerca de 32 ms.
/// </summary>
public sealed class SupressorRuido
{
    private const int Quadro = 512;                 // 32 ms a 16 kHz
    private const int Salto = Quadro / 2;
    private const int Faixas = Quadro / 2 + 1;
    private const int QuadrosAprendizado = 20;      // ~0,32 s
    private const double FatorSubtracao = 1.5;
    private const double GanhoMinimo = 0.15;        // atenuação máxima de ~16 dB
    private const double TaxaAtualizacao = 0.02;

    private readonly double[] _janela = new double[Quadro];
    private readonly double[] _re = new double[Quadro];
    private readonly double[] _im = new double[Quadro];
    private readonly double[] _ruido = new double[Faixas];
    private readonly double[] _acumulado = new double[Faixas];
    private readonly double[] _ola = new double[Quadro];
    private readonly List<float> _pendente = new();
    private int _quadrosVistos;
    private bool _aprendido;

    public SupressorRuido()
    {
        // Janela raiz de Hann: analise e síntese somadas dão ganho constante com salto de 50%.
        for (int i = 0; i < Quadro; i++)
        {
            _janela[i] = Math.Sqrt(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Quadro));
        }
    }

    /// <summary>Esquece o ruído aprendido e recomeça a medição (usar ao ligar a redução).</summary>
    public void Reset()
    {
        Array.Clear(_ruido);
        Array.Clear(_acumulado);
        Array.Clear(_ola);
        _pendente.Clear();
        _quadrosVistos = 0;
        _aprendido = false;
    }

    /// <summary>Recebe um bloco de 16 kHz e devolve o bloco já limpo (pode vir um pouco menor ou maior, por causa do atraso).</summary>
    public float[] Processar(float[] entrada)
    {
        _pendente.AddRange(entrada);
        var saida = new List<float>(entrada.Length);

        while (_pendente.Count >= Quadro)
        {
            for (int i = 0; i < Quadro; i++)
            {
                _re[i] = _pendente[i] * _janela[i];
                _im[i] = 0;
            }

            Fft(_re, _im, inversa: false);
            ProcessarEspectro();
            Fft(_re, _im, inversa: true);

            for (int i = 0; i < Quadro; i++)
            {
                _ola[i] += _re[i] * _janela[i];
            }

            for (int i = 0; i < Salto; i++)
            {
                saida.Add((float)_ola[i]);
            }

            Array.Copy(_ola, Salto, _ola, 0, Quadro - Salto);
            Array.Clear(_ola, Quadro - Salto, Salto);
            _pendente.RemoveRange(0, Salto);
        }

        return saida.ToArray();
    }

    private void ProcessarEspectro()
    {
        if (!_aprendido)
        {
            // Ainda aprendendo: o bloco passa sem redução.
            for (int k = 0; k < Faixas; k++)
            {
                _acumulado[k] += _re[k] * _re[k] + _im[k] * _im[k];
            }

            if (++_quadrosVistos >= QuadrosAprendizado)
            {
                for (int k = 0; k < Faixas; k++)
                {
                    _ruido[k] = _acumulado[k] / QuadrosAprendizado;
                }
                _aprendido = true;
            }
            return;
        }

        for (int k = 0; k < Faixas; k++)
        {
            double potencia = _re[k] * _re[k] + _im[k] * _im[k];

            // Faixa parecida com o ruído: atualiza o piso. Faixas com voz não entram aqui.
            if (potencia < 2 * _ruido[k])
            {
                _ruido[k] = (1 - TaxaAtualizacao) * _ruido[k] + TaxaAtualizacao * potencia;
            }

            double ganho = 1 - FatorSubtracao * _ruido[k] / (potencia + 1e-12);
            ganho = Math.Sqrt(Math.Max(ganho, GanhoMinimo * GanhoMinimo));

            _re[k] *= ganho;
            _im[k] *= ganho;

            // Espelho do espectro real: a outra metade precisa do mesmo ganho.
            if (k > 0 && k < Quadro / 2)
            {
                _re[Quadro - k] *= ganho;
                _im[Quadro - k] *= ganho;
            }
        }
    }

    /// <summary>FFT iterativa de base 2. A inversa já divide por N.</summary>
    private static void Fft(double[] re, double[] im, bool inversa)
    {
        int n = re.Length;

        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }
            j ^= bit;

            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (int len = 2; len <= n; len <<= 1)
        {
            double angulo = 2 * Math.PI / len * (inversa ? 1 : -1);
            double wRe = Math.Cos(angulo);
            double wIm = Math.Sin(angulo);

            for (int i = 0; i < n; i += len)
            {
                double curRe = 1, curIm = 0;
                for (int j = 0; j < len / 2; j++)
                {
                    int a = i + j;
                    int b = a + len / 2;
                    double tRe = re[b] * curRe - im[b] * curIm;
                    double tIm = re[b] * curIm + im[b] * curRe;
                    re[b] = re[a] - tRe;
                    im[b] = im[a] - tIm;
                    re[a] += tRe;
                    im[a] += tIm;

                    double novoRe = curRe * wRe - curIm * wIm;
                    curIm = curRe * wIm + curIm * wRe;
                    curRe = novoRe;
                }
            }
        }

        if (inversa)
        {
            for (int i = 0; i < n; i++)
            {
                re[i] /= n;
                im[i] /= n;
            }
        }
    }
}
