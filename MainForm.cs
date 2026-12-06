using ThuUmVoiceController.Audio;
using ThuUmVoiceController.Configuracao;
using ThuUmVoiceController.Controles;
using ThuUmVoiceController.Dicionario;
using ThuUmVoiceController.Jogo;
using ThuUmVoiceController.Reconhecimento;

namespace ThuUmVoiceController;

/// <summary>Tela: ajustes do microfone, escolha do motor (sherpa-onnx ou Whisper), resultado na barra de status e aprendizagem.</summary>
public sealed class MainForm : Form
{
    private const int GanhoMinDb = -20;
    private const int GanhoMaxDb = 30;

    private readonly MonitorMicrofone _monitor = new();
    private readonly EnviadorShout _enviadorShout = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 50 };
    private IReconhecedor? _reconhecedor;
    private BuscadorShouts? _buscador;
    private readonly AjustesUsuario _ajustes = AjustesUsuario.Carregar();
    private bool _preenchendoMicrofones;

    private readonly GroupBox _grupo = new() { Text = "Ajustes do Microfone", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12) };
    private readonly TableLayoutPanel _tabela = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 9, AutoSize = true };

    private readonly ComboBox _cmbMotor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _cmbApi = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _cmbMicrofone = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TrackBar _tbGanho = new() { Minimum = GanhoMinDb, Maximum = GanhoMaxDb, Value = 0, TickFrequency = 5, Dock = DockStyle.Fill };
    private readonly Label _lblGanho = new() { AutoSize = true, Width = 80, TextAlign = ContentAlignment.MiddleRight };
    private readonly TrackBar _tbSensibilidade = new() { Minimum = 0, Maximum = 100, Value = 85, TickFrequency = 10, Dock = DockStyle.Fill };
    private readonly Label _lblSensibilidade = new() { AutoSize = true, Width = 200, TextAlign = ContentAlignment.MiddleRight };
    private readonly MedidorNivel _medidor = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 6) };
    private readonly Button _btnCaptar = new() { Text = "Iniciar captação", AutoSize = true };
    private readonly Label _lblNivel = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly CheckBox _chkFiltro = new() { Text = "Filtro anti-chiado e passa-alta", AutoSize = true, Margin = new Padding(0, 4, 16, 0) };
    private readonly CheckBox _chkDica = new() { Text = "Dica de vocabulário ao Whisper", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly CheckBox _chkReducaoRuido = new() { Text = "Redução de ruído", AutoSize = true, Margin = new Padding(0, 4, 16, 0) };
    private readonly CheckBox _chkAprendizagem = new() { Text = "Ligar Aprendizagem", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
    private readonly GroupBox _grupoAprendizagem = new() { Text = "Aprendizagem", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12) };
    private readonly ToolTip _dicas = new() { InitialDelay = 400, AutoPopDelay = 15000, ReshowDelay = 200, ShowAlways = true };
    private readonly StatusStrip _barra = new();
    private readonly ToolStripStatusLabel _lblStatus = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };

    public MainForm()
    {
        Text = "Thu'um Voice Controller";
        Font = new Font("Segoe UI", 9f);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        // A altura acompanha o conteúdo; a largura mínima mantém as caixas sem espremer.
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(656, 0);
        Padding = new Padding(12);

        _cmbMotor.Items.AddRange(new object[] { "sherpa-onnx (streaming, inglês)", "Whisper (base, inglês)" });
        _cmbMotor.SelectedIndex = Math.Clamp(_ajustes.Motor, 0, 1);

        _cmbApi.Items.AddRange(new object[] { "WaveInEvent (MME)", "WasapiCapture (WASAPI)" });
        _cmbApi.SelectedIndex = Math.Clamp(_ajustes.Api, 0, 1);

        ConstruirLayout();
        ConfigurarDicas();

        _tbGanho.Value = Math.Clamp(_ajustes.Ganho, GanhoMinDb, GanhoMaxDb);
        _tbSensibilidade.Value = Math.Clamp(_ajustes.Sensibilidade, 0, 100);
        _chkFiltro.Checked = _ajustes.FiltroPassaBaixa;
        _chkDica.Checked = _ajustes.DicaVocabulario;
        _monitor.FiltroPassaBaixa = _ajustes.FiltroPassaBaixa;

        _chkReducaoRuido.Checked = _ajustes.ReducaoRuido;
        _monitor.PassaAlta = _ajustes.FiltroPassaBaixa;
        _monitor.ReducaoRuido = _ajustes.ReducaoRuido;
        _chkReducaoRuido.CheckedChanged += (_, _) => _monitor.ReducaoRuido = _chkReducaoRuido.Checked;
        _chkAprendizagem.Checked = _ajustes.Aprendizagem;

        _chkFiltro.CheckedChanged += (_, _) =>
        {
            // Um checkbox controla o passa-baixa (anti-chiado) e o passa-alta.
            _monitor.FiltroPassaBaixa = _chkFiltro.Checked;
            _monitor.PassaAlta = _chkFiltro.Checked;
            ReiniciarSeAtivo();
        };
        _chkDica.CheckedChanged += (_, _) =>
        {
            if (_cmbMotor.SelectedIndex == 1)
            {
                TrocarMotor(); // o prompt é lido na criação do motor Whisper
            }
        };

        _cmbMotor.SelectedIndexChanged += (_, _) =>
        {
            AtualizarDicaVocabulario();
            TrocarMotor();
        };
        AtualizarDicaVocabulario();
        _cmbApi.SelectedIndexChanged += (_, _) => PreencherMicrofones();
        _cmbMicrofone.SelectedIndexChanged += (_, _) =>
        {
            if (!_preenchendoMicrofones && _cmbMicrofone.SelectedItem is Microfone escolhido)
            {
                _ajustes.Microfone = escolhido.Nome;
            }
            ReiniciarSeAtivo();
        };
        _tbGanho.ValueChanged += (_, _) => AplicarGanho();
        _tbSensibilidade.ValueChanged += (_, _) => AplicarSensibilidade();
        _btnCaptar.Click += (_, _) => AlternarCaptacao();
        _timer.Tick += (_, _) => AtualizarNivel();
        _monitor.BlocoAudio += (_, amostras) => _reconhecedor?.Enfileirar(amostras);
        FormClosing += (_, _) =>
        {
            _timer.Stop();
            _monitor.Dispose();
            _reconhecedor?.Dispose();
            _enviadorShout.Dispose();

            _ajustes.Motor = _cmbMotor.SelectedIndex;
            _ajustes.Api = _cmbApi.SelectedIndex;
            _ajustes.Ganho = _tbGanho.Value;
            _ajustes.Sensibilidade = _tbSensibilidade.Value;
            _ajustes.FiltroPassaBaixa = _chkFiltro.Checked;
            _ajustes.DicaVocabulario = _chkDica.Checked;
            _ajustes.ReducaoRuido = _chkReducaoRuido.Checked;
            _ajustes.Aprendizagem = _chkAprendizagem.Checked;
            _ajustes.Salvar();
        };
        Load += (_, _) =>
        {
            GerarFoneticaInicial();
            AplicarGanho();
            AplicarSensibilidade();
            TrocarMotor();
            PreencherMicrofones();
            _timer.Start();
        };
    }

    /// <summary>Cria o motor escolhido no combo. Para a captação antes, para não enfileirar áudio num motor descartado.</summary>
    private void TrocarMotor()
    {
        bool estavaAtivo = _monitor.Ativo;
        _monitor.Parar();

        _reconhecedor?.Dispose();
        _reconhecedor = null;

        try
        {
            IReconhecedor novo;
            if (_cmbMotor.SelectedIndex == 1)
            {
                var configWhisper = ConfigWhisper.Carregar();
                configWhisper.Prompt = _chkDica.Checked ? MontarDicaVocabulario() : "";
                novo = new ReconhecedorWhisper(configWhisper);
            }
            else
            {
                novo = new ReconhecedorSherpa(ConfigSherpa.Carregar());
            }

            novo.LimiarDb = LimiarAtual();
            novo.FalaReconhecida += (_, texto) =>
            {
                if (!IsDisposed)
                {
                    BeginInvoke(new Action(() => MostrarResultado(texto)));
                }
            };

            _reconhecedor = novo;
            Text = $"Thu'um Voice Controller  —  {novo.Nome} ativo";
        }
        catch (Exception ex)
        {
            Text = "Thu'um Voice Controller  —  reconhecedor indisponível";
            MessageBox.Show(this, $"Não foi possível carregar o motor de reconhecimento:\n{ex.Message}", "Modelo não carregado",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        if (estavaAtivo)
        {
            IniciarCaptacao();
        }
    }

    /// <summary>Recria Fonetica.json a partir do cadastro de shouts, para incluir shouts novos a cada início.</summary>
    private void GerarFoneticaInicial()
    {
        try
        {
            GeradorFonetica.GerarArquivo(PastasDados.Base);
            _buscador = BuscadorShouts.Carregar(PastasDados.Aprendizado);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível gerar o Fonetica.json:\n{ex.Message}", "Dicionário fonético",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>Abre a janela para cadastrar a grafia ouvida. Se salvar, recria o Fonetica.json.</summary>
    private void AbrirEnsino(string texto)
    {
        using var janela = new JanelaEnsinar(texto, PastasDados.Base);
        if (janela.ShowDialog(this) == DialogResult.OK)
        {
            GerarFoneticaInicial();
        }
    }

    /// <summary>Abre a lista de aprendizados. Se algo foi removido, recria o Fonetica.json.</summary>
    private void AbrirAprendizados()
    {
        using var janela = new JanelaAprendizados();
        janela.ShowDialog(this);
        if (janela.Alterou)
        {
            GerarFoneticaInicial();
        }
    }

    /// <summary>Mostra o que foi ouvido: acerto na barra de status; sem acerto, popup de ensino (se a aprendizagem estiver ligada).</summary>
    private void MostrarResultado(string texto)
    {
        string motor = _reconhecedor?.Nome ?? "(nenhum)";

        if (_buscador is null)
        {
            LogReconhecimento.RegistrarSemDicionario(motor, texto);
            MessageBox.Show(this, $"Ouvi: \"{texto}\"\n\nO dicionário de shouts não está carregado.", "Reconhecimento",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        ResultadoBusca resultado = _buscador.Buscar(texto);
        LogReconhecimento.Registrar(motor, texto, resultado);

        if (resultado.Melhores.Count == 0)
        {
            if (!_chkAprendizagem.Checked)
            {
                _lblStatus.Text = $"Ouvi: \"{texto}\"  —  não entendi nenhum shout parecido";
                return;
            }

            using var aviso = new JanelaNaoEntendi(texto);
            if (aviso.ShowDialog(this) == DialogResult.Yes)
            {
                AbrirEnsino(texto);
            }
            return;
        }

        // Empate (mais de um shout): nada é executado no jogo. Acerto único acima de 70%: envia ao Skyrim.
        if (resultado.Melhores.Count == 1)
        {
            // Nível = quantidade de palavras ouvidas (1 a 3), como no Z do jogo.
            int palavrasOuvidas = texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            int nivel = Math.Clamp(palavrasOuvidas, 1, 3);
            string shoutEscolhido = resultado.Melhores[0].Shout;
            _enviadorShout.Enviar(shoutEscolhido, FormIdDoShout(shoutEscolhido), nivel);
        }

        static string Descrever(Candidato c)
        {
            string palavra = c.Palavras.Contains(' ') ? "as palavras" : "a palavra";
            string detalhe = c.Exata ? "" : $" ({c.Pontuacao:P0} de semelhança)";
            return $"Você falou {palavra} {c.Palavras} do Shout: {c.Shout}{detalhe}";
        }

        _lblStatus.Text = $"Ouvi: \"{texto}\"  —  " + string.Join("  |  ", resultado.Melhores.Select(Descrever));
    }

    /// <summary>Id do shout no jogo (de Shouts.json), ou null se o shout não tiver FormId cadastrado.</summary>
    private static string? FormIdDoShout(string shout) =>
        GeradorFonetica.CarregarCadastro(Path.Combine(PastasDados.Base, "Shouts.json"))
            .FirstOrDefault(s => string.Equals(s.Shout, shout, StringComparison.OrdinalIgnoreCase))?.FormId;

    /// <summary>
    /// Dica para o Whisper: as palavras que o usuário fala em cada shout (de Shouts.json), como "Fus Ro Dah, Raan Mir Tah, ...".
    /// </summary>
    private static string MontarDicaVocabulario() =>
        string.Join(", ", GeradorFonetica.CarregarCadastro(Path.Combine(PastasDados.Base, "Shouts.json"))
            .Select(s => string.Join(" ", s.Palavras)));

    /// <summary>A dica de vocabulário só vale para o Whisper: fica habilitada apenas quando ele é o motor escolhido.</summary>
    private void AtualizarDicaVocabulario() => _chkDica.Enabled = _cmbMotor.SelectedIndex == 1;

    /// <summary>Texto de ajuda (tooltip) de cada campo, mostrado ao passar o mouse sobre ele.</summary>
    private void ConfigurarDicas()
    {
        _dicas.SetToolTip(_cmbMotor,
            "Motor de reconhecimento. sherpa-onnx reconhece em streaming, conforme você fala. " +
            "Whisper analisa cada trecho de fala depois que ele termina.");
        _dicas.SetToolTip(_cmbApi,
            "Forma de acesso ao microfone. WASAPI é o padrão moderno do Windows. " +
            "WaveInEvent (MME) é a opção antiga, útil se o microfone não aparecer no WASAPI.");
        _dicas.SetToolTip(_cmbMicrofone,
            "Dispositivo de entrada usado para captar a sua voz.");
        _dicas.SetToolTip(_tbGanho,
            "Amplifica ou reduz o sinal do microfone antes da análise, em dB. " +
            "Aumente se a voz ficar baixa na barra; diminua se ela passar do vermelho.");
        _dicas.SetToolTip(_lblGanho, "Valor atual do ganho, em dB.");
        _dicas.SetToolTip(_tbSensibilidade,
            "Limiar de fala. Quanto maior, mais sons baixos são considerados fala. " +
            "A linha branca na barra mostra esse limiar.");
        _dicas.SetToolTip(_lblSensibilidade, "Sensibilidade atual e o limiar equivalente, em dB.");
        _dicas.SetToolTip(_medidor,
            "Nível do microfone em tempo real. Verde: normal. Amarelo: alto. " +
            "Vermelho: perto do corte, com risco de distorção. A linha branca é o limiar de fala.");
        _dicas.SetToolTip(_btnCaptar,
            "Inicia ou para a captação do microfone e o reconhecimento de voz.");
        _dicas.SetToolTip(_lblNivel, "Nível atual em dB e indicação de fala detectada.");
        _dicas.SetToolTip(_chkFiltro,
            "Filtro anti-chiado (passa-baixa) e passa-alta, que corta zumbido e vibração. " +
            "O passa-baixa vale a partir da próxima captação.");
        _dicas.SetToolTip(_chkDica,
            "Envia as palavras de cada shout ao Whisper como dica de vocabulário, o que ajuda a reconhecê-las. " +
            "Só afeta o motor Whisper.");
        _dicas.SetToolTip(_chkReducaoRuido,
            "Reduz o ruído de fundo constante, como ventilador ou ar-condicionado. " +
            "O ruído é medido nos primeiros instantes após iniciar a captação.");
        _dicas.SetToolTip(_chkAprendizagem,
            "Quando ligada, se nenhum shout for reconhecido, abre a janela para ensinar a grafia ouvida. " +
            "Desligada, o resultado aparece só na barra de status.");
        _lblStatus.ToolTipText = "Último resultado: o que foi ouvido e qual shout foi reconhecido.";
    }

    private void ConstruirLayout()
    {
        _tabela.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _tabela.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _tabela.Controls.Add(Ui.Rotulo("Motor:"), 0, 0);
        _tabela.Controls.Add(_cmbMotor, 1, 0);

        _tabela.Controls.Add(Ui.Rotulo("Captura (API):"), 0, 1);
        _tabela.Controls.Add(_cmbApi, 1, 1);

        _tabela.Controls.Add(Ui.Rotulo("Microfone:"), 0, 2);
        _tabela.Controls.Add(_cmbMicrofone, 1, 2);

        _tabela.Controls.Add(Ui.Rotulo("Ganho:"), 0, 3);
        _tabela.Controls.Add(_tbGanho, 1, 3);
        _tabela.Controls.Add(_lblGanho, 2, 3);

        _tabela.Controls.Add(Ui.Rotulo("Sensibilidade:"), 0, 4);
        _tabela.Controls.Add(_tbSensibilidade, 1, 4);
        _tabela.Controls.Add(_lblSensibilidade, 2, 4);

        _tabela.Controls.Add(Ui.Rotulo("Captação:"), 0, 5);
        _tabela.Controls.Add(_medidor, 1, 5);
        _tabela.SetColumnSpan(_medidor, 2);

        _tabela.Controls.Add(_btnCaptar, 0, 6);
        _tabela.Controls.Add(_lblNivel, 1, 6);
        _tabela.SetColumnSpan(_lblNivel, 2);

        var opcoes = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        opcoes.Controls.Add(_chkFiltro);
        opcoes.Controls.Add(_chkDica);
        _tabela.Controls.Add(Ui.Rotulo("Melhorias:"), 0, 7);
        _tabela.Controls.Add(opcoes, 1, 7);
        _tabela.SetColumnSpan(opcoes, 2);

        var ruido = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        ruido.Controls.Add(_chkReducaoRuido);
        _tabela.Controls.Add(ruido, 1, 8);
        _tabela.SetColumnSpan(ruido, 2);

        for (int i = 0; i < _tabela.RowCount; i++)
        {
            _tabela.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        _grupo.Controls.Add(_tabela);

        var btnAprendizados = new Button { Text = "Aprendizados...", AutoSize = true, Margin = new Padding(16, 0, 0, 0) };
        btnAprendizados.Click += (_, _) => AbrirAprendizados();
        _dicas.SetToolTip(btnAprendizados, "Lista as grafias e sequências que você ensinou, para remover as que estiverem erradas.");
        var linhaAprendizagem = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        linhaAprendizagem.Controls.Add(_chkAprendizagem);
        linhaAprendizagem.Controls.Add(btnAprendizados);
        _grupoAprendizagem.Controls.Add(linhaAprendizagem);

        _barra.Items.Add(_lblStatus);
        Controls.Add(_barra);
        Controls.Add(_grupoAprendizagem);
        Controls.Add(_grupo);
    }

    private ApiCaptura ApiSelecionada => _cmbApi.SelectedIndex == 1 ? ApiCaptura.Wasapi : ApiCaptura.WaveInEvent;

    private void PreencherMicrofones()
    {
        bool estavaAtivo = _monitor.Ativo;
        _monitor.Parar();

        _preenchendoMicrofones = true;
        try
        {
            var lista = ApiSelecionada == ApiCaptura.Wasapi
                ? MonitorMicrofone.ListarWasapi()
                : MonitorMicrofone.ListarWaveIn();

            _cmbMicrofone.BeginUpdate();
            _cmbMicrofone.Items.Clear();
            _cmbMicrofone.Items.AddRange(lista.ToArray());
            _cmbMicrofone.EndUpdate();

            if (_cmbMicrofone.Items.Count > 0)
            {
                int indice = lista.FindIndex(m => m.Nome == _ajustes.Microfone);
                _cmbMicrofone.SelectedIndex = indice >= 0 ? indice : 0;
            }
        }
        finally
        {
            _preenchendoMicrofones = false;
        }

        if (_cmbMicrofone.Items.Count == 0)
        {
            _lblNivel.Text = "Nenhum microfone encontrado para esta API.";
        }

        _btnCaptar.Text = "Iniciar captação";
        if (estavaAtivo)
        {
            IniciarCaptacao();
        }
    }

    private void ReiniciarSeAtivo()
    {
        if (_monitor.Ativo)
        {
            IniciarCaptacao();
        }
    }

    private void AlternarCaptacao()
    {
        if (_monitor.Ativo)
        {
            _monitor.Parar();
            _btnCaptar.Text = "Iniciar captação";
            _lblNivel.Text = "Parado";
            _medidor.NivelDb = -60;
            return;
        }

        IniciarCaptacao();
    }

    private void IniciarCaptacao()
    {
        if (_cmbMicrofone.SelectedItem is not Microfone microfone)
        {
            _lblNivel.Text = "Selecione um microfone.";
            return;
        }

        try
        {
            _monitor.Iniciar(ApiSelecionada, microfone);
            _btnCaptar.Text = "Parar captação";
        }
        catch (Exception ex)
        {
            _monitor.Parar();
            _btnCaptar.Text = "Iniciar captação";
            MessageBox.Show(this, $"Não foi possível iniciar o microfone:\n{ex.Message}", "Erro de captação",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AplicarGanho()
    {
        int ganho = _tbGanho.Value;
        _monitor.GanhoDb = ganho;
        _lblGanho.Text = $"{ganho:+0;-0;0} dB";
    }

    /// <summary>Sensibilidade 100% = limiar -55 dBFS (aceita sons baixos); 0% = limiar -15 dBFS (só fala alta).</summary>
    private void AplicarSensibilidade()
    {
        double limiar = LimiarAtual();
        _medidor.LimiarDb = limiar;
        if (_reconhecedor is not null)
        {
            _reconhecedor.LimiarDb = limiar;
        }
        _lblSensibilidade.Text = $"{_tbSensibilidade.Value}%  (limiar {limiar:F0} dB)";
    }

    private double LimiarAtual() => LimiarDaSensibilidade(_tbSensibilidade.Value);

    private static double LimiarDaSensibilidade(int sensibilidade) => -15 - sensibilidade * 0.4;

    private void AtualizarNivel()
    {
        if (!_monitor.Ativo)
        {
            return;
        }

        double nivel = _monitor.LerNivelDb(); // já inclui o ganho
        _medidor.NivelDb = nivel;

        bool falou = nivel >= _medidor.LimiarDb;
        _lblNivel.Text = $"{nivel:F1} dB   {(falou ? "● fala detectada" : "")}";
    }
}
