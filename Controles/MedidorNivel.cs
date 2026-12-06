namespace ThuUmVoiceController.Controles;

/// <summary>
/// Barra de captação do microfone em segmentos, estilo medidor de áudio: verde (normal), amarelo (alto)
/// e vermelho (perto do corte). Os segmentos acesos são os que o nível já alcançou.
/// Mostra também a linha do limiar de sensibilidade.
/// </summary>
public sealed class MedidorNivel : Control
{
    private const double MinDb = -60;
    private const double MaxDb = 0;
    private const double LimiteAmareloDb = -23; // 8 segmentos amarelos (de -22 a -8 dB)
    private const double LimiteVermelhoDb = -7; // últimos 3 segmentos (-6, -4 e -2 dB)
    private const int Segmentos = 30;
    private const int Espaco = 2;

    // Pincéis fixos: criados uma vez, reutilizados a cada repintura.
    private static readonly Brush VerdeAceso = new SolidBrush(Color.LimeGreen);
    private static readonly Brush AmareloAceso = new SolidBrush(Color.Gold);
    private static readonly Brush VermelhoAceso = new SolidBrush(Color.Red);
    private static readonly Brush VerdeApagado = new SolidBrush(Color.FromArgb(35, 60, 35));
    private static readonly Brush AmareloApagado = new SolidBrush(Color.FromArgb(60, 55, 25));
    private static readonly Brush VermelhoApagado = new SolidBrush(Color.FromArgb(70, 30, 30));
    private static readonly Pen LinhaLimiar = new(Color.White, 2);
    private static readonly Pen Borda = new(Color.Gray);

    private double _nivelDb = MinDb;
    private double _limiarDb = -40;

    public MedidorNivel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 34;
        BackColor = Color.FromArgb(28, 28, 28);
    }

    /// <summary>Nível atual em dBFS (já com ganho).</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public double NivelDb
    {
        get => _nivelDb;
        set
        {
            double novo = Math.Clamp(value, MinDb, MaxDb);
            if (novo != _nivelDb)
            {
                _nivelDb = novo;
                Invalidate();
            }
        }
    }

    /// <summary>Limiar de sensibilidade em dBFS, desenhado como linha branca.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public double LimiarDb
    {
        get => _limiarDb;
        set
        {
            _limiarDb = Math.Clamp(value, MinDb, MaxDb);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        var area = ClientRectangle;
        area.Inflate(-1, -1);

        double passoDb = (MaxDb - MinDb) / Segmentos;
        double larguraSeg = (area.Width - Espaco * (Segmentos - 1)) / (double)Segmentos;

        for (int i = 0; i < Segmentos; i++)
        {
            double inicioDb = MinDb + i * passoDb;
            bool aceso = _nivelDb >= inicioDb + passoDb / 2;

            Brush pincel = inicioDb < LimiteAmareloDb
                ? (aceso ? VerdeAceso : VerdeApagado)
                : inicioDb < LimiteVermelhoDb
                    ? (aceso ? AmareloAceso : AmareloApagado)
                    : (aceso ? VermelhoAceso : VermelhoApagado);

            int x1 = area.Left + (int)Math.Round(i * (larguraSeg + Espaco));
            int x2 = area.Left + (int)Math.Round(i * (larguraSeg + Espaco) + larguraSeg);
            g.FillRectangle(pincel, x1, area.Top, x2 - x1, area.Height);
        }

        // Linha do limiar de sensibilidade.
        int xLimiar = X(area, _limiarDb);
        g.DrawLine(LinhaLimiar, xLimiar, area.Top, xLimiar, area.Bottom);

        g.DrawRectangle(Borda, area);
    }

    private static int X(Rectangle area, double db) =>
        area.Left + (int)Math.Round((db - MinDb) / (MaxDb - MinDb) * area.Width);
}
