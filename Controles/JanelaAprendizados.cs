using ThuUmVoiceController.Dicionario;

namespace ThuUmVoiceController.Controles;

/// <summary>Lista os aprendizados (palavras e sequências) e permite remover um. Informa se algo mudou.</summary>
public sealed class JanelaAprendizados : Form
{
    private sealed record Item(string Texto, Action Remover);

    private readonly ListBox _lista = new() { Width = 360, Height = 220, IntegralHeight = false };
    private readonly List<Item> _itens = new();

    public bool Alterou { get; private set; }

    public JanelaAprendizados()
    {
        Text = "Aprendizados";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(390, 290);

        var remover = new Button { Text = "Remover selecionado", AutoSize = true, Location = new Point(12, 250) };
        var fechar = new Button { Text = "Fechar", AutoSize = true, DialogResult = DialogResult.OK, Location = new Point(290, 250) };
        remover.Click += (_, _) => Remover();

        _lista.Location = new Point(12, 12);
        Controls.Add(_lista);
        Controls.Add(remover);
        Controls.Add(fechar);
        AcceptButton = fechar;
        CancelButton = fechar;

        Carregar();
    }

    private void Carregar()
    {
        _itens.Clear();

        foreach (var (palavra, grafias) in AprendizadoVariantes.Carregar().OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            foreach (string grafia in grafias)
            {
                string p = palavra;
                string g = grafia;
                _itens.Add(new Item($"palavra: {p}  ←  {g}", () => AprendizadoVariantes.Remover(p, g)));
            }
        }

        foreach (SinonimoFrase sin in AprendizadoSinonimos.Carregar())
        {
            foreach (string grafia in sin.Grafias)
            {
                string g = grafia;
                var palavras = sin.Palavras.ToList();
                string shout = sin.Shout;
                _itens.Add(new Item($"sequência: {string.Join(" ", palavras)} ({shout})  ←  {g}",
                    () => AprendizadoSinonimos.RemoverGrafia(shout, palavras, g)));
            }
        }

        _lista.Items.Clear();
        foreach (Item item in _itens)
        {
            _lista.Items.Add(item.Texto);
        }
    }

    private void Remover()
    {
        int indice = _lista.SelectedIndex;
        if (indice < 0 || indice >= _itens.Count)
        {
            return;
        }

        _itens[indice].Remover();
        Alterou = true;
        Carregar();
    }
}
