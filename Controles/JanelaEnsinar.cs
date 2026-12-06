using ThuUmVoiceController.Dicionario;

namespace ThuUmVoiceController.Controles;

/// <summary>
/// Cadastra o que o usuário quis dizer. Marque as palavras do shout que ele tentou falar:
/// - uma palavra marcada: vira grafia alternativa dessa palavra;
/// - duas ou mais: vira sinônimo da sequência inteira (ex.: "woodnah" = Wuld + Nah).
/// </summary>
public sealed class JanelaEnsinar : Form
{
    private sealed record ItemShout(string Shout, IReadOnlyList<string> Palavras)
    {
        public override string ToString() => Shout;
    }

    private sealed record ItemPalavra(int Posicao, string Palavra)
    {
        public override string ToString() => $"{Posicao} - {Palavra}";
    }

    private readonly string _pastaDicionario;
    private readonly ComboBox _cmbShout = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckedListBox _clbPalavras = new() { Width = 260, Height = 90, CheckOnClick = true };
    private readonly TextBox _txtGrafias = new() { Width = 260 };
    private readonly Label _lblDica = new()
    {
        AutoSize = true,
        ForeColor = Color.DimGray,
        MaximumSize = new Size(260, 0),
        Text = "Marque as palavras que você queria dizer. Separe sinônimos por vírgula.",
    };

    public JanelaEnsinar(string ouvido, string pastaDicionario)
    {
        _pastaDicionario = pastaDicionario;

        Text = "Ensinar grafia";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9f);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        foreach (CadastroShout shout in GeradorFonetica.CarregarCadastro(Path.Combine(pastaDicionario, "Shouts.json")))
        {
            _cmbShout.Items.Add(new ItemShout(shout.Shout, shout.Palavras));
        }
        _cmbShout.SelectedIndexChanged += (_, _) => PreencherPalavras();
        _txtGrafias.Text = GeradorFonetica.Normalizar(ouvido);

        var tabela = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
        tabela.Controls.Add(Ui.Rotulo("Shout:"), 0, 0);
        tabela.Controls.Add(_cmbShout, 1, 0);
        tabela.Controls.Add(Ui.Rotulo("Palavras que queria dizer:"), 0, 1);
        tabela.Controls.Add(_clbPalavras, 1, 1);
        tabela.Controls.Add(Ui.Rotulo("Grafia ouvida:"), 0, 2);
        tabela.Controls.Add(_txtGrafias, 1, 2);
        tabela.Controls.Add(new Label(), 0, 3);
        tabela.Controls.Add(_lblDica, 1, 3);

        var salvar = new Button { Text = "Salvar", AutoSize = true };
        var cancelar = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
        salvar.Click += (_, _) => Salvar();

        var botoes = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
        botoes.Controls.Add(cancelar);
        botoes.Controls.Add(salvar);

        var raiz = new TableLayoutPanel { AutoSize = true, ColumnCount = 1 };
        raiz.Controls.Add(tabela, 0, 0);
        raiz.Controls.Add(botoes, 0, 1);
        Controls.Add(raiz);

        AcceptButton = salvar;
        CancelButton = cancelar;

        if (_cmbShout.Items.Count > 0)
        {
            _cmbShout.SelectedIndex = 0;
        }
    }

    private void PreencherPalavras()
    {
        _clbPalavras.Items.Clear();
        if (_cmbShout.SelectedItem is not ItemShout shout)
        {
            return;
        }

        for (int i = 0; i < shout.Palavras.Count; i++)
        {
            _clbPalavras.Items.Add(new ItemPalavra(i + 1, shout.Palavras[i]));
        }
    }

    private void Salvar()
    {
        var marcadas = _clbPalavras.CheckedItems.OfType<ItemPalavra>().OrderBy(p => p.Posicao).ToList();
        if (_cmbShout.SelectedItem is not ItemShout shout || marcadas.Count == 0)
        {
            MessageBox.Show(this, "Escolha o shout e marque pelo menos uma palavra.", "Ensinar grafia",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var grafias = _txtGrafias.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(GeradorFonetica.Normalizar)
            .Where(g => g.Length > 0)
            .Distinct()
            .ToList();

        if (grafias.Count == 0)
        {
            MessageBox.Show(this, "Informe pelo menos uma grafia.", "Ensinar grafia", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (marcadas.Count == 1)
        {
            // Uma palavra: grafia alternativa da palavra.
            string palavra = marcadas[0].Palavra;
            List<string> conflitos = AprendizadoVariantes.Conflitos(palavra, grafias, _pastaDicionario);
            if (conflitos.Count > 0 && !Confirmar(conflitos))
            {
                return;
            }

            AprendizadoVariantes.Adicionar(palavra, grafias);
            LogReconhecimento.RegistrarAprendizado(shout.Shout, new[] { palavra }, grafias);
        }
        else
        {
            // Sequência: sinônimo da frase inteira.
            var palavras = marcadas.Select(p => p.Palavra).ToList();
            AprendizadoSinonimos.Adicionar(shout.Shout, palavras, grafias);
            LogReconhecimento.RegistrarAprendizado(shout.Shout, palavras, grafias);
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private bool Confirmar(List<string> conflitos)
    {
        var resposta = MessageBox.Show(this,
            "Estas grafias já são usadas por outras palavras:\n\n• " + string.Join("\n• ", conflitos) +
            "\n\nSalvar mesmo assim?",
            "Possível conflito", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        return resposta == DialogResult.Yes;
    }
}
