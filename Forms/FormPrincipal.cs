using System.Text;
using RenomearTudo.Core;

namespace RenomearTudo.Forms;

public sealed class FormPrincipal : Form
{
    private enum SubstituirAction
    {
        None,
        ReplaceText,
        ChangeExtension,
        ReplaceInExtension,
        ReplaceCharAt,
        FindAndReplaceCharAt,
        ChangeCase
    }

    private enum EliminarAction
    {
        None,
        Subsequence,
        Special
    }

    private readonly List<FileItem> _files = new();
    private readonly Stack<PreviewSnapshotItem[]> _undoStack = new();
    private List<DiskRenamePair> _lastDiskBatch = new();
    private readonly HashSet<string> _stopList;
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _liveTimer;

    private int _sortColumn = -1;
    private bool _sortAscending = true;
    private bool _suppressPreviewCellEvent;
    private bool _livePreviewArmed;
    private bool _layoutSideBySide;
    private string? _lastFolder;

    private SubstituirAction _lastSubstituirAction = SubstituirAction.ReplaceText;
    private EliminarAction _lastEliminarAction = EliminarAction.Subsequence;

    // Toolbar & Status
    private ToolStripButton _btnAplicarTop = null!;
    private ToolStripButton _btnDesfazerDisco = null!;
    private ToolStripButton _btnAlternarLayout = null!;
    private ToolStripStatusLabel _lblStatus = null!;
    private ToolStripProgressBar _progressBar = null!;

    // Split & Tabs
    private SplitContainer _split = null!;
    private TabControl _tabs = null!;
    private TabPage _tabArquivos = null!;
    private TabPage _tabSubstituir = null!;
    private TabPage _tabInserir = null!;
    private TabPage _tabEliminar = null!;
    private TabPage _tabIndexado = null!;
    private TabPage _tabMp3 = null!;
    private TabPage _tabRegex = null!;

    // Tab 1: Arquivos selecionados
    private ListView _lvArquivos = null!;
    private Label _lblTotalArquivos = null!;
    private RadioButton _rbOrdemAsc = null!;
    private RadioButton _rbOrdemDesc = null!;
    private RadioButton _rbOrdemAleatoria = null!;

    // Tab 2: Substituir
    private TextBox _txtSubLocalizar = null!;
    private TextBox _txtSubPor = null!;
    private CheckBox _chkSubCase = null!;
    private RadioButton _rbSubTodas = null!;
    private RadioButton _rbSubPrimeira = null!;
    private TextBox _txtExtNova = null!;
    private TextBox _txtExtLocalizar = null!;
    private TextBox _txtExtPor = null!;
    private NumericUpDown _numCaractPos = null!;
    private TextBox _txtCaractPor = null!;
    private NumericUpDown _numLocCaractPos = null!;
    private TextBox _txtLocCaractFind = null!;
    private TextBox _txtLocCaractPor = null!;
    private RadioButton[] _rbCaseModes = null!;

    // Tab 3: Inserir
    private RadioButton _rbInsPrefixo = null!;
    private RadioButton _rbInsSufixo = null!;
    private RadioButton _rbInsPosicao = null!;
    private NumericUpDown _numInsPosicao = null!;
    private RadioButton[] _rbInsConteudo = null!;
    private TextBox _txtInsTexto = null!;

    // Tab 4: Eliminar
    private RadioButton _rbElimIniPos = null!;
    private RadioButton _rbElimIniChar = null!;
    private NumericUpDown _numElimIniPos = null!;
    private TextBox _txtElimIniChar = null!;
    private RadioButton _rbElimFimTotal = null!;
    private RadioButton _rbElimFimPos = null!;
    private RadioButton _rbElimFimChar = null!;
    private NumericUpDown _numElimFimPos = null!;
    private TextBox _txtElimFimChar = null!;
    private RadioButton[] _rbElimEspecial = null!;

    // Tab 5: Padrão indexado
    private RadioButton[] _rbIdxEstilo = null!;
    private NumericUpDown _numIdxIniciar = null!;
    private NumericUpDown _numIdxIncremento = null!;
    private TextBox _txtIdxPrefixo = null!;
    private TextBox _txtIdxSufixo = null!;

    // Tab 6: MP3
    private TextBox _txtMp3Padrao = null!;
    private RadioButton _rbMp3Todas = null!;
    private RadioButton _rbMp3PeloMenosUma = null!;
    private RadioButton _rbMp3Branco = null!;
    private RadioButton _rbMp3Substituir = null!;
    private TextBox _txtMp3TextoBranco = null!;
    private RadioButton _rbMp3Completo = null!;
    private RadioButton _rbMp3Comeco = null!;
    private RadioButton _rbMp3Final = null!;

    // Tab 7: Expressões Regulares
    private TextBox _txtRegexExpr = null!;
    private TextBox _txtRegexSubs = null!;
    private CheckBox _chkRegexPrimeira = null!;
    private CheckBox _chkRegexMenor = null!;
    private CheckBox _chkRegexManter = null!;
    private CheckBox _chkRegexCase = null!;

    // Persistent Preview Panel
    private Label _lblPreviaHeader = null!;
    private Label _lblPreviaHint = null!;
    private CheckBox _chkLivePreview = null!;
    private DataGridView _gridPrevia = null!;
    private Label _lblNomeOriginal = null!;
    private Label _lblNomeNovo = null!;
    private Button _btnDesfazerPrevia = null!;
    private CheckBox _chkLimparAposAplicar = null!;

    public FormPrincipal(string[] initialArgs)
    {
        _stopList = RenameEngine.LoadStopList();
        _liveTimer = new System.Windows.Forms.Timer { Interval = 75 };
        _liveTimer.Tick += (_, _) =>
        {
            _liveTimer.Stop();
            RefreshPreviewGrid(keepSelection: true);
        };

        Text = "Renomear Tudo";
        Size = new Size(920, 760);
        MinimumSize = new Size(860, 620);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9F);
        KeyPreview = true;
        AllowDrop = true;

        BuildUI();
        WireDragAndDrop();
        WireLivePreviewEvents();

        Shown += (_, _) => ApplyDefaultSplitterDistance();

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.O) { e.SuppressKeyPress = true; IncluirArquivos(); }
            else if (e.Control && e.KeyCode == Keys.D) { e.SuppressKeyPress = true; IncluirPastas(); }
            else if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AplicarAlteracoesNoDisco(); }
            else if (e.Control && e.KeyCode == Keys.Z && !_gridPrevia.IsCurrentCellInEditMode && ActiveControl is not TextBoxBase)
            {
                e.SuppressKeyPress = true;
                DesfazerUltimaAlteracao();
            }
        };

        if (initialArgs.Length > 0)
        {
            AddPaths(initialArgs);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _liveTimer.Dispose();
            _toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private void BuildUI()
    {
        // Top Toolbar
        var toolStrip = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            Padding = new Padding(6, 4, 6, 4),
            ImageScalingSize = new Size(20, 20),
            BackColor = Color.FromArgb(245, 247, 250),
            RenderMode = ToolStripRenderMode.System
        };

        _btnAplicarTop = new ToolStripButton("✔ Aplicar alterações")
        {
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(16, 110, 60),
            ToolTipText = "Aplica as alterações aos arquivos definitivamente (Ctrl+Enter)",
            Padding = new Padding(6, 4, 6, 4)
        };
        _btnAplicarTop.Click += (_, _) => AplicarAlteracoesNoDisco();

        var btnIncluirArq = new ToolStripButton("+ Incluir arquivos")
        {
            ToolTipText = "Selecione os arquivos a serem renomeados (Ctrl+O)",
            Padding = new Padding(6, 4, 6, 4)
        };
        btnIncluirArq.Click += (_, _) => IncluirArquivos();

        var btnIncluirPastas = new ToolStripButton("📁 Incluir pastas")
        {
            ToolTipText = "Inclua pastas e subpastas inteiras com opção de filtragem (Ctrl+D)",
            Padding = new Padding(6, 4, 6, 4)
        };
        btnIncluirPastas.Click += (_, _) => IncluirPastas();

        var btnListagem = new ToolStripButton("☰ Listagem")
        {
            ToolTipText = "Gerar uma listagem dos arquivos selecionados",
            Padding = new Padding(6, 4, 6, 4)
        };
        btnListagem.Click += (_, _) => GerarListagem();

        _btnDesfazerDisco = new ToolStripButton("↩ Desfazer no disco")
        {
            ToolTipText = "Reverte a última renomeação aplicada em disco",
            Enabled = false,
            Padding = new Padding(6, 4, 6, 4)
        };
        _btnDesfazerDisco.Click += (_, _) => DesfazerUltimoLoteNoDisco();

        _btnAlternarLayout = new ToolStripButton("◫ Prévia ao lado")
        {
            ToolTipText = "Alterna o painel de visualização entre embaixo e ao lado direito",
            Padding = new Padding(6, 4, 6, 4)
        };
        _btnAlternarLayout.Click += (_, _) => AlternarLayoutPrevia();

        var btnSobre = new ToolStripButton("Sobre")
        {
            ToolTipText = "Sobre o Renomear Tudo",
            Padding = new Padding(6, 4, 6, 4)
        };
        btnSobre.Click += (_, _) => { using var f = new FormAbout(); f.ShowDialog(this); };

        var btnFechar = new ToolStripButton("Fechar")
        {
            ToolTipText = "Sair do Renomear Tudo",
            Padding = new Padding(6, 4, 6, 4)
        };
        btnFechar.Click += (_, _) => Close();

        toolStrip.Items.AddRange(new ToolStripItem[]
        {
            _btnAplicarTop,
            new ToolStripSeparator(),
            btnIncluirArq,
            btnIncluirPastas,
            btnListagem,
            new ToolStripSeparator(),
            _btnDesfazerDisco,
            _btnAlternarLayout,
            new ToolStripSeparator(),
            btnSobre,
            btnFechar
        });

        // Status Strip
        var statusStrip = new StatusStrip { SizingGrip = true };
        _lblStatus = new ToolStripStatusLabel("Pronto. Arraste arquivos ou pastas para cá, ou clique em Incluir arquivos.")
        {
            Spring = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        _progressBar = new ToolStripProgressBar
        {
            Size = new Size(180, 16),
            Style = ProgressBarStyle.Continuous,
            Minimum = 0,
            Maximum = 100,
            Value = 0
        };
        statusStrip.Items.Add(_lblStatus);
        statusStrip.Items.Add(_progressBar);

        // Main SplitContainer: Panel1 = Editing Tabs, Panel2 = Persistent Live Preview
        _split = new SplitContainer
        {
            Size = new Size(900, 680),
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 6,
            Panel1MinSize = 0,
            Panel2MinSize = 0,
            BackColor = Color.FromArgb(225, 229, 236)
        };
        _split.Panel1.BackColor = SystemColors.Control;
        _split.Panel2.BackColor = SystemColors.Control;

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(10, 5)
        };

        _tabArquivos = BuildTabArquivos();
        _tabSubstituir = BuildTabSubstituir();
        _tabInserir = BuildTabInserir();
        _tabEliminar = BuildTabEliminar();
        _tabIndexado = BuildTabIndexado();
        _tabMp3 = BuildTabMp3();
        _tabRegex = BuildTabRegex();

        _tabs.TabPages.AddRange(new[]
        {
            _tabArquivos, _tabSubstituir, _tabInserir, _tabEliminar, _tabIndexado, _tabMp3, _tabRegex
        });

        _tabs.SelectedIndexChanged += (_, _) =>
        {
            // Ao trocar de aba, limpa simulação anterior até o usuário mexer nos controles desta aba
            _livePreviewArmed = false;
            RefreshPreviewGrid(keepSelection: true);
        };

        var pnlTop = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 6, 8, 4) };
        pnlTop.Controls.Add(_tabs);
        _split.Panel1.Controls.Add(pnlTop);

        _split.Panel2.Controls.Add(BuildPersistentPreviewPanel());

        Controls.Add(_split);
        Controls.Add(toolStrip);
        Controls.Add(statusStrip);
    }

    private void ApplyDefaultSplitterDistance()
    {
        try
        {
            if (_split.Orientation == Orientation.Horizontal)
            {
                if (_split.Height > 400)
                {
                    _split.Panel1MinSize = 200;
                    _split.Panel2MinSize = 155;
                }
                int target = Math.Min(445, Math.Max(_split.Panel1MinSize, _split.Height - 230));
                if (target >= _split.Panel1MinSize && _split.Height - target >= _split.Panel2MinSize)
                    _split.SplitterDistance = target;
            }
            else
            {
                if (_split.Width > 760)
                {
                    _split.Panel1MinSize = 400;
                    _split.Panel2MinSize = 300;
                }
                int target = Math.Min(850, Math.Max(_split.Panel1MinSize, _split.Width - 430));
                if (target >= _split.Panel1MinSize && _split.Width - target >= _split.Panel2MinSize)
                    _split.SplitterDistance = target;
            }
        }
        catch
        {
            // Ignora se janela estiver minimizada
        }
    }

    private void AlternarLayoutPrevia()
    {
        _layoutSideBySide = !_layoutSideBySide;
        _split.Panel1MinSize = 0;
        _split.Panel2MinSize = 0;

        if (_layoutSideBySide)
        {
            if (WindowState == FormWindowState.Normal && Width < 1260)
            {
                Width = Math.Min(1340, Screen.FromControl(this).WorkingArea.Width - 40);
                Height = Math.Min(650, Screen.FromControl(this).WorkingArea.Height - 40);
            }
            _split.Orientation = Orientation.Vertical;
            _btnAlternarLayout.Text = "⬓ Prévia abaixo";
        }
        else
        {
            _split.Orientation = Orientation.Horizontal;
            _btnAlternarLayout.Text = "◫ Prévia ao lado";
            if (WindowState == FormWindowState.Normal)
            {
                Width = 920;
                Height = Math.Min(760, Screen.FromControl(this).WorkingArea.Height - 40);
            }
        }
        ApplyDefaultSplitterDistance();
    }

    // ==================== PERSISTENT PREVIEW PANEL ====================

    private Control BuildPersistentPreviewPanel()
    {
        var root = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 8, 6),
            BackColor = SystemColors.Control
        };

        // Header bar above the grid
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 28
        };

        _lblPreviaHeader = new Label
        {
            Text = "Visualização / Prévia",
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 90, 157),
            AutoSize = true,
            Location = new Point(2, 5)
        };

        _chkLivePreview = new CheckBox
        {
            Text = "Pré-visualização ao vivo",
            Checked = true,
            AutoSize = true,
            Location = new Point(210, 4)
        };
        _toolTip.SetToolTip(_chkLivePreview, "Mostra em azul o efeito da aba atual enquanto você digita ou altera opções");
        _chkLivePreview.CheckedChanged += (_, _) => RefreshPreviewGrid(keepSelection: true);

        _lblPreviaHint = new Label
        {
            Text = "Verde: confirmado  •  Azul: simulação ao vivo  •  Clique nas células para editar manualmente",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(390, 6)
        };

        pnlHeader.Controls.AddRange(new Control[] { _lblPreviaHeader, _chkLivePreview, _lblPreviaHint });
        pnlHeader.Resize += (_, _) =>
        {
            _lblPreviaHint.Left = Math.Max(_chkLivePreview.Right + 16, pnlHeader.ClientSize.Width - _lblPreviaHint.Width - 4);
        };

        // Preview DataGridView
        _gridPrevia = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle
        };

        var colOrig = new DataGridViewTextBoxColumn { Name = "Original", HeaderText = "Arquivo Original", ReadOnly = true, FillWeight = 36 };
        var colNovo = new DataGridViewTextBoxColumn { Name = "NovoNome", HeaderText = "Novo nome", ReadOnly = false, FillWeight = 38 };
        var colExt = new DataGridViewTextBoxColumn { Name = "Extensao", HeaderText = "Extensão", ReadOnly = false, FillWeight = 11 };
        var colStatus = new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", ReadOnly = true, FillWeight = 15 };

        _gridPrevia.Columns.AddRange(colOrig, colNovo, colExt, colStatus);
        foreach (DataGridViewColumn c in _gridPrevia.Columns)
            c.SortMode = DataGridViewColumnSortMode.NotSortable;

        _gridPrevia.SelectionChanged += (_, _) => UpdateSelectedPreviewLabels();
        _gridPrevia.CellBeginEdit += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.RowIndex < _files.Count)
            {
                // Ao editar manualmente, garante edição sobre o valor confirmado (não sobre simulação)
                _livePreviewArmed = false;
                var item = _files[e.RowIndex];
                _suppressPreviewCellEvent = true;
                _gridPrevia.Rows[e.RowIndex].Cells[1].Value = item.NewName;
                _gridPrevia.Rows[e.RowIndex].Cells[2].Value = item.NewExtension;
                _suppressPreviewCellEvent = false;
                PushUndoSnapshot();
            }
        };
        _gridPrevia.CellEndEdit += (_, e) =>
        {
            if (_suppressPreviewCellEvent || e.RowIndex < 0 || e.RowIndex >= _files.Count) return;
            var item = _files[e.RowIndex];
            string val = Convert.ToString(_gridPrevia.Rows[e.RowIndex].Cells[e.ColumnIndex].Value) ?? string.Empty;
            if (e.ColumnIndex == 1) item.NewName = val;
            else if (e.ColumnIndex == 2) item.NewExtension = val.Trim().TrimStart('.');
            RefreshPreviewGrid(keepSelection: true);
        };

        // Footer bar below the grid
        var pnlFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 76
        };

        _lblNomeOriginal = new Label
        {
            Text = "Nome original :",
            AutoSize = true,
            Location = new Point(2, 4),
            ForeColor = SystemColors.GrayText
        };
        _lblNomeNovo = new Label
        {
            Text = "Novo nome     :",
            AutoSize = true,
            Location = new Point(2, 21),
            Font = new Font("Segoe UI", 8.75F, FontStyle.Bold)
        };

        var btnRestaurar = new Button
        {
            Text = "Restaurar originais",
            Location = new Point(2, 42),
            Size = new Size(146, 30)
        };
        btnRestaurar.Click += (_, _) => RestaurarOriginais();

        _btnDesfazerPrevia = new Button
        {
            Text = "Desfazer (Ctrl+Z)",
            Location = new Point(156, 42),
            Size = new Size(136, 30),
            Enabled = false
        };
        _btnDesfazerPrevia.Click += (_, _) => DesfazerUltimaAlteracao();

        _chkLimparAposAplicar = new CheckBox
        {
            Text = "Limpar lista após aplicar",
            AutoSize = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(540, 48)
        };

        var btnAplicar = new Button
        {
            Text = "✔ Aplicar alterações",
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            BackColor = Color.FromArgb(24, 118, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(718, 42),
            Size = new Size(170, 30)
        };
        btnAplicar.FlatAppearance.BorderSize = 0;
        btnAplicar.Click += (_, _) => AplicarAlteracoesNoDisco();

        pnlFooter.Controls.AddRange(new Control[]
        {
            _lblNomeOriginal, _lblNomeNovo, btnRestaurar, _btnDesfazerPrevia, _chkLimparAposAplicar, btnAplicar
        });
        pnlFooter.Resize += (_, _) =>
        {
            btnAplicar.Left = pnlFooter.ClientSize.Width - btnAplicar.Width - 2;
            _chkLimparAposAplicar.Left = btnAplicar.Left - _chkLimparAposAplicar.Width - 14;
        };

        root.Controls.Add(_gridPrevia);
        root.Controls.Add(pnlHeader);
        root.Controls.Add(pnlFooter);
        return root;
    }

    // ==================== TAB 1: ARQUIVOS SELECIONADOS ====================

    private TabPage BuildTabArquivos()
    {
        var page = new TabPage("Arquivos selecionados") { Padding = new Padding(8) };

        var lblHeader = new Label
        {
            Text = "Arquivos Selecionados (arraste arquivos ou pastas aqui, ou clique nos cabeçalhos para ordenar):",
            AutoSize = true,
            Location = new Point(10, 8)
        };

        _lvArquivos = new ListView
        {
            Location = new Point(10, 28),
            Size = new Size(790, 294),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HideSelection = false
        };
        _lvArquivos.Columns.Add("Nome", 230);
        _lvArquivos.Columns.Add("Extensão", 72, HorizontalAlignment.Center);
        _lvArquivos.Columns.Add("Data", 125, HorizontalAlignment.Center);
        _lvArquivos.Columns.Add("Tamanho (KB)", 95, HorizontalAlignment.Right);
        _lvArquivos.Columns.Add("Caminho", 250);

        _lvArquivos.ColumnClick += (_, e) => SortByColumn(e.Column);
        _lvArquivos.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) RemoverSelecionados();
        };

        var btnUp = new Button
        {
            Text = "▲",
            Location = new Point(808, 42),
            Size = new Size(44, 32),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        _toolTip.SetToolTip(btnUp, "Mover para cima");
        btnUp.Click += (_, _) => MoverSelecionados(-1);

        var btnDown = new Button
        {
            Text = "▼",
            Location = new Point(808, 82),
            Size = new Size(44, 32),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        _toolTip.SetToolTip(btnDown, "Mover para baixo");
        btnDown.Click += (_, _) => MoverSelecionados(1);

        var btnRemove = new Button
        {
            Text = "✕",
            ForeColor = Color.Firebrick,
            Location = new Point(808, 134),
            Size = new Size(44, 32),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        _toolTip.SetToolTip(btnRemove, "Remover selecionados da relação (Delete)");
        btnRemove.Click += (_, _) => RemoverSelecionados();

        var btnLimpar = new Button
        {
            Text = "Limpar",
            Font = new Font("Segoe UI", 7.5F),
            Location = new Point(806, 176),
            Size = new Size(48, 32),
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        _toolTip.SetToolTip(btnLimpar, "Limpar toda a lista");
        btnLimpar.Click += (_, _) => LimparTudo();

        var pnlTotal = new Panel
        {
            BorderStyle = BorderStyle.FixedSingle,
            Location = new Point(10, 336),
            Size = new Size(200, 40),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            BackColor = Color.FromArgb(248, 249, 252)
        };
        _lblTotalArquivos = new Label
        {
            Text = "Total: 0 Arquivo(s)",
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Location = new Point(10, 10)
        };
        pnlTotal.Controls.Add(_lblTotalArquivos);

        var grpOrdem = new GroupBox
        {
            Text = "Ordem",
            Location = new Point(222, 328),
            Size = new Size(578, 50),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };

        _rbOrdemAsc = new RadioButton { Text = "Ascendente", Checked = true, AutoSize = true, Location = new Point(16, 20) };
        _rbOrdemDesc = new RadioButton { Text = "Descendente", AutoSize = true, Location = new Point(150, 20) };
        _rbOrdemAleatoria = new RadioButton { Text = "Aleatória (embaralhar)", AutoSize = true, Location = new Point(290, 20) };

        _rbOrdemAsc.Click += (_, _) => AplicarOrdenacaoRadio();
        _rbOrdemDesc.Click += (_, _) => AplicarOrdenacaoRadio();
        _rbOrdemAleatoria.Click += (_, _) => AplicarOrdenacaoRadio();

        grpOrdem.Controls.AddRange(new Control[] { _rbOrdemAsc, _rbOrdemDesc, _rbOrdemAleatoria });

        page.Controls.AddRange(new Control[]
        {
            lblHeader, _lvArquivos, btnUp, btnDown, btnRemove, btnLimpar, pnlTotal, grpOrdem
        });
        return page;
    }

    // ==================== TAB 2: SUBSTITUIR ====================

    private TabPage BuildTabSubstituir()
    {
        var page = new TabPage("Substituir") { AutoScroll = true };

        // Left Top: Localizar e Substituir
        var grpLocSub = new GroupBox
        {
            Text = "Localizar e Substituir",
            Location = new Point(14, 10),
            Size = new Size(345, 204)
        };
        grpLocSub.Controls.Add(new Label { Text = "Localizar:", AutoSize = true, Location = new Point(14, 26) });
        _txtSubLocalizar = new TextBox { Location = new Point(110, 22), Size = new Size(218, 24) };
        grpLocSub.Controls.Add(_txtSubLocalizar);

        grpLocSub.Controls.Add(new Label { Text = "Substituir por:", AutoSize = true, Location = new Point(14, 56) });
        _txtSubPor = new TextBox { Location = new Point(110, 52), Size = new Size(218, 24) };
        grpLocSub.Controls.Add(_txtSubPor);

        _chkSubCase = new CheckBox
        {
            Text = "Coincidir maiúsculas e minúsculas",
            AutoSize = true,
            Location = new Point(14, 84)
        };
        grpLocSub.Controls.Add(_chkSubCase);

        var grpOcor = new GroupBox
        {
            Text = "Ocorrências",
            Location = new Point(14, 108),
            Size = new Size(314, 50)
        };
        _rbSubTodas = new RadioButton { Text = "Todas", Checked = true, AutoSize = true, Location = new Point(14, 20) };
        _rbSubPrimeira = new RadioButton { Text = "Somente a primeira", AutoSize = true, Location = new Point(116, 20) };
        grpOcor.Controls.AddRange(new Control[] { _rbSubTodas, _rbSubPrimeira });
        grpLocSub.Controls.Add(grpOcor);

        var btnSubAplicar = MakeApplyButton(new Point(108, 166));
        btnSubAplicar.Click += (_, _) => RunPreviewOperation("Localizar e Substituir", () =>
            RenameEngine.ReplaceText(_files, _txtSubLocalizar.Text, _txtSubPor.Text, _chkSubCase.Checked, _rbSubPrimeira.Checked));
        grpLocSub.Controls.Add(btnSubAplicar);

        // Left Bottom: Extensão
        var grpExt = new GroupBox
        {
            Text = "Extensão",
            Location = new Point(14, 220),
            Size = new Size(345, 178)
        };
        grpExt.Controls.Add(new Label { Text = "Mudar Extensão para:", AutoSize = true, Location = new Point(14, 20) });
        grpExt.Controls.Add(new Label { Text = "*.", AutoSize = true, Location = new Point(16, 44) });
        _txtExtNova = new TextBox { Location = new Point(36, 40), Size = new Size(134, 24) };
        var btnExtMudar = MakeApplyButton(new Point(188, 38));
        btnExtMudar.Click += (_, _) => RunPreviewOperation("Mudar Extensão", () =>
            RenameEngine.ChangeExtension(_files, _txtExtNova.Text));

        var sep = new Label { BorderStyle = BorderStyle.Fixed3D, Location = new Point(14, 76), Size = new Size(314, 2) };

        grpExt.Controls.Add(new Label { Text = "Localizar e Substituir na Extensão", AutoSize = true, Location = new Point(14, 86) });
        grpExt.Controls.Add(new Label { Text = "Localizar:", AutoSize = true, Location = new Point(14, 114) });
        _txtExtLocalizar = new TextBox { Location = new Point(84, 110), Size = new Size(86, 24) };
        grpExt.Controls.Add(new Label { Text = "Subst. por:", AutoSize = true, Location = new Point(14, 144) });
        _txtExtPor = new TextBox { Location = new Point(84, 140), Size = new Size(86, 24) };
        var btnExtSub = MakeApplyButton(new Point(188, 124));
        btnExtSub.Click += (_, _) => RunPreviewOperation("Substituir na Extensão", () =>
            RenameEngine.ReplaceInExtension(_files, _txtExtLocalizar.Text, _txtExtPor.Text));

        grpExt.Controls.AddRange(new Control[]
        {
            _txtExtNova, btnExtMudar, sep, _txtExtLocalizar, _txtExtPor, btnExtSub
        });

        // Right Top: Substituir caractere na posição específica
        var grpCarPos = new GroupBox
        {
            Text = "Substituir caractere na posição específica (começa em 1)",
            Location = new Point(372, 10),
            Size = new Size(466, 98)
        };
        grpCarPos.Controls.Add(new Label { Text = "Posição:", AutoSize = true, Location = new Point(14, 30) });
        _numCaractPos = new NumericUpDown { Location = new Point(72, 26), Size = new Size(68, 24), Minimum = 1, Maximum = 999, Value = 1 };
        grpCarPos.Controls.Add(new Label { Text = "Substituir por:", AutoSize = true, Location = new Point(162, 30) });
        _txtCaractPor = new TextBox { Location = new Point(256, 26), Size = new Size(56, 24), MaxLength = 1 };
        var btnCarPos = MakeApplyButton(new Point(322, 24));
        btnCarPos.Click += (_, _) => RunPreviewOperation("Substituir caractere na posição", () =>
            RenameEngine.ReplaceCharAt(_files, (int)_numCaractPos.Value, _txtCaractPor.Text));
        grpCarPos.Controls.AddRange(new Control[] { _numCaractPos, _txtCaractPor, btnCarPos });

        // Right Middle: Localizar e Substituir caractere na posição
        var grpLocCar = new GroupBox
        {
            Text = "Localizar e Substituir caractere na posição (coinc. mai/min)",
            Location = new Point(372, 114),
            Size = new Size(466, 100)
        };
        grpLocCar.Controls.Add(new Label { Text = "Posição:", AutoSize = true, Location = new Point(14, 28) });
        _numLocCaractPos = new NumericUpDown { Location = new Point(72, 24), Size = new Size(68, 24), Minimum = 1, Maximum = 999, Value = 1 };
        grpLocCar.Controls.Add(new Label { Text = "Localizar:", AutoSize = true, Location = new Point(162, 28) });
        _txtLocCaractFind = new TextBox { Location = new Point(226, 24), Size = new Size(56, 24), MaxLength = 1 };
        grpLocCar.Controls.Add(new Label { Text = "Substituir por:", AutoSize = true, Location = new Point(14, 62) });
        _txtLocCaractPor = new TextBox { Location = new Point(108, 58), Size = new Size(56, 24), MaxLength = 1 };
        var btnLocCar = MakeApplyButton(new Point(322, 56));
        btnLocCar.Click += (_, _) => RunPreviewOperation("Localizar e Substituir caractere na posição", () =>
            RenameEngine.FindAndReplaceCharAt(_files, (int)_numLocCaractPos.Value, _txtLocCaractFind.Text, _txtLocCaractPor.Text));
        grpLocCar.Controls.AddRange(new Control[] { _numLocCaractPos, _txtLocCaractFind, _txtLocCaractPor, btnLocCar });

        // Right Bottom: Maiúsculas e Minúsculas
        var grpCase = new GroupBox
        {
            Text = "Maiúsculas e Minúsculas",
            Location = new Point(372, 220),
            Size = new Size(466, 178)
        };
        string[] caseLabels =
        {
            "Converter tudo para minúsculas",
            "Converter tudo para maiúsculas",
            "Somente inicial maiúscula",
            "Iniciais de palavras em maiúsculas",
            "Iniciais de palavras em maiúsculas (exceto preposições)"
        };
        _rbCaseModes = new RadioButton[caseLabels.Length];
        for (int i = 0; i < caseLabels.Length; i++)
        {
            _rbCaseModes[i] = new RadioButton
            {
                Text = caseLabels[i],
                Checked = i == 0,
                AutoSize = true,
                Location = new Point(16, 22 + i * 23)
            };
            grpCase.Controls.Add(_rbCaseModes[i]);
        }
        var btnCase = MakeApplyButton(new Point(166, 140));
        btnCase.Click += (_, _) =>
        {
            int idx = Array.FindIndex(_rbCaseModes, r => r.Checked);
            var mode = (CaseTransformMode)Math.Max(0, idx);
            RunPreviewOperation("Maiúsculas e Minúsculas", () =>
                RenameEngine.ChangeCase(_files, mode, _stopList));
        };
        grpCase.Controls.Add(btnCase);

        page.Controls.AddRange(new Control[] { grpLocSub, grpExt, grpCarPos, grpLocCar, grpCase });
        return page;
    }

    // ==================== TAB 3: INSERIR ====================

    private TabPage BuildTabInserir()
    {
        var page = new TabPage("Inserir") { AutoScroll = true };

        var grpOuter = new GroupBox
        {
            Text = "Inserir texto ou data no nome do arquivo",
            Location = new Point(14, 10),
            Size = new Size(824, 384)
        };

        var grpPos = new GroupBox
        {
            Text = "Posição:",
            Location = new Point(28, 24),
            Size = new Size(310, 152)
        };
        _rbInsPrefixo = new RadioButton { Text = "Prefixo (início do nome)", Checked = true, AutoSize = true, Location = new Point(18, 28) };
        _rbInsSufixo = new RadioButton { Text = "Sufixo (final do nome)", AutoSize = true, Location = new Point(18, 62) };
        _rbInsPosicao = new RadioButton { Text = "Posição específica", AutoSize = true, Location = new Point(18, 96) };
        grpPos.Controls.AddRange(new Control[] { _rbInsPrefixo, _rbInsSufixo, _rbInsPosicao });

        var grpPosEsp = new GroupBox
        {
            Text = "Posição Específica",
            Location = new Point(28, 188),
            Size = new Size(310, 118),
            Enabled = false
        };
        grpPosEsp.Controls.Add(new Label
        {
            Text = "O primeiro caractere começa em 1.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(18, 28)
        });
        _numInsPosicao = new NumericUpDown
        {
            Location = new Point(92, 62),
            Size = new Size(100, 24),
            Minimum = 1,
            Maximum = 999,
            Value = 1
        };
        grpPosEsp.Controls.Add(_numInsPosicao);

        void SyncPosEnabled(object? s, EventArgs e) => grpPosEsp.Enabled = _rbInsPosicao.Checked;
        _rbInsPrefixo.CheckedChanged += SyncPosEnabled;
        _rbInsSufixo.CheckedChanged += SyncPosEnabled;
        _rbInsPosicao.CheckedChanged += SyncPosEnabled;

        var grpConteudo = new GroupBox
        {
            Text = "Inserir",
            Location = new Point(366, 24),
            Size = new Size(428, 152)
        };
        string[] insLabels =
        {
            "Texto",
            "Data atual (dd-mm-aaaa)",
            "Data atual (dd-mm-aa)",
            "Data e hora atuais (dd-mm-aaaa_hh-mm)",
            "Data do arquivo (dd-mm-aaaa)"
        };
        _rbInsConteudo = new RadioButton[insLabels.Length];
        for (int i = 0; i < insLabels.Length; i++)
        {
            _rbInsConteudo[i] = new RadioButton
            {
                Text = insLabels[i],
                Checked = i == 0,
                AutoSize = true,
                Location = new Point(18, 22 + i * 24)
            };
            grpConteudo.Controls.Add(_rbInsConteudo[i]);
        }

        var grpTexto = new GroupBox
        {
            Text = "Texto",
            Location = new Point(366, 188),
            Size = new Size(428, 118)
        };
        grpTexto.Controls.Add(new Label
        {
            Text = "Lembre-se de incluir espaços ou outros caracteres de separação.",
            Location = new Point(18, 24),
            Size = new Size(390, 28),
            ForeColor = SystemColors.GrayText
        });
        _txtInsTexto = new TextBox
        {
            Location = new Point(18, 62),
            Size = new Size(388, 24)
        };
        grpTexto.Controls.Add(_txtInsTexto);

        _rbInsConteudo[0].CheckedChanged += (_, _) => grpTexto.Enabled = _rbInsConteudo[0].Checked;

        var btnAplicar = MakeApplyButton(new Point(345, 332));
        btnAplicar.Click += (_, _) =>
        {
            var posMode = _rbInsPrefixo.Checked ? InsertPositionMode.Prefix :
                          _rbInsSufixo.Checked ? InsertPositionMode.Suffix :
                          InsertPositionMode.SpecificPosition;
            int contentIdx = Array.FindIndex(_rbInsConteudo, r => r.Checked);
            var contentMode = (InsertContentMode)Math.Max(0, contentIdx);
            RunPreviewOperation("Inserir", () =>
                RenameEngine.InsertText(_files, posMode, (int)_numInsPosicao.Value, contentMode, _txtInsTexto.Text));
        };

        grpOuter.Controls.AddRange(new Control[] { grpPos, grpPosEsp, grpConteudo, grpTexto, btnAplicar });
        page.Controls.Add(grpOuter);
        return page;
    }

    // ==================== TAB 4: ELIMINAR ====================

    private TabPage BuildTabEliminar()
    {
        var page = new TabPage("Eliminar") { AutoScroll = true };

        var grpSub = new GroupBox
        {
            Text = "Eliminar subsequência de caracteres (o primeiro caractere começa em 1)",
            Location = new Point(14, 10),
            Size = new Size(824, 222)
        };

        var grpIni = new GroupBox
        {
            Text = "Posição Inicial",
            Location = new Point(20, 28),
            Size = new Size(380, 126)
        };
        _rbElimIniPos = new RadioButton { Text = "Especificar posição:", Checked = true, AutoSize = true, Location = new Point(16, 32) };
        _numElimIniPos = new NumericUpDown { Location = new Point(186, 30), Size = new Size(68, 24), Minimum = 1, Maximum = 999, Value = 1 };
        _rbElimIniChar = new RadioButton { Text = "Posição que contiver o caractere:", AutoSize = true, Location = new Point(16, 76) };
        _txtElimIniChar = new TextBox { Location = new Point(256, 74), Size = new Size(44, 24), MaxLength = 1, Enabled = false };
        _rbElimIniPos.CheckedChanged += (_, _) =>
        {
            _numElimIniPos.Enabled = _rbElimIniPos.Checked;
            _txtElimIniChar.Enabled = _rbElimIniChar.Checked;
        };
        grpIni.Controls.AddRange(new Control[] { _rbElimIniPos, _numElimIniPos, _rbElimIniChar, _txtElimIniChar });

        var grpFim = new GroupBox
        {
            Text = "Posição Final",
            Location = new Point(420, 28),
            Size = new Size(382, 126)
        };
        _rbElimFimTotal = new RadioButton { Text = "Até o final do nome", Checked = true, AutoSize = true, Location = new Point(16, 24) };
        _rbElimFimPos = new RadioButton { Text = "Especificar posição:", AutoSize = true, Location = new Point(16, 56) };
        _numElimFimPos = new NumericUpDown { Location = new Point(186, 54), Size = new Size(68, 24), Minimum = 1, Maximum = 999, Value = 1, Enabled = false };
        _rbElimFimChar = new RadioButton { Text = "Posição que contiver o caractere:", AutoSize = true, Location = new Point(16, 88) };
        _txtElimFimChar = new TextBox { Location = new Point(258, 86), Size = new Size(44, 24), MaxLength = 1, Enabled = false };

        void SyncFim(object? s, EventArgs e)
        {
            _numElimFimPos.Enabled = _rbElimFimPos.Checked;
            _txtElimFimChar.Enabled = _rbElimFimChar.Checked;
        }
        _rbElimFimTotal.CheckedChanged += SyncFim;
        _rbElimFimPos.CheckedChanged += SyncFim;
        _rbElimFimChar.CheckedChanged += SyncFim;

        grpFim.Controls.AddRange(new Control[] { _rbElimFimTotal, _rbElimFimPos, _numElimFimPos, _rbElimFimChar, _txtElimFimChar });

        var btnElimSub = MakeApplyButton(new Point(345, 174));
        btnElimSub.Click += (_, _) =>
        {
            var iniMode = _rbElimIniPos.Checked ? DeleteStartMode.SpecificPosition : DeleteStartMode.PositionOfChar;
            var fimMode = _rbElimFimTotal.Checked ? DeleteEndMode.UntilEnd :
                          _rbElimFimPos.Checked ? DeleteEndMode.SpecificPosition :
                          DeleteEndMode.PositionOfChar;
            RunPreviewOperation("Eliminar subsequência", () =>
                RenameEngine.DeleteSubsequence(
                    _files, iniMode, (int)_numElimIniPos.Value, _txtElimIniChar.Text,
                    fimMode, (int)_numElimFimPos.Value, _txtElimFimChar.Text));
        };

        grpSub.Controls.AddRange(new Control[] { grpIni, grpFim, btnElimSub });

        var grpEsp = new GroupBox
        {
            Text = "Eliminar Caracteres Especiais",
            Location = new Point(14, 244),
            Size = new Size(824, 148)
        };
        string[] espLabels =
        {
            "Todos os espaços",
            "Espaços duplicados",
            "Acentuação",
            "Caracteres numéricos"
        };
        _rbElimEspecial = new RadioButton[espLabels.Length];
        for (int i = 0; i < espLabels.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            _rbElimEspecial[i] = new RadioButton
            {
                Text = espLabels[i],
                Checked = i == 0,
                AutoSize = true,
                Location = new Point(148 + col * 290, 30 + row * 32)
            };
            grpEsp.Controls.Add(_rbElimEspecial[i]);
        }

        var btnElimEsp = MakeApplyButton(new Point(345, 102));
        btnElimEsp.Click += (_, _) =>
        {
            int idx = Array.FindIndex(_rbElimEspecial, r => r.Checked);
            var mode = (DeleteSpecialMode)Math.Max(0, idx);
            RunPreviewOperation("Eliminar Caracteres Especiais", () =>
                RenameEngine.DeleteSpecial(_files, mode));
        };
        grpEsp.Controls.Add(btnElimEsp);

        page.Controls.AddRange(new Control[] { grpSub, grpEsp });
        return page;
    }

    // ==================== TAB 5: PADRÃO INDEXADO ====================

    private TabPage BuildTabIndexado()
    {
        var page = new TabPage("Padrão indexado") { AutoScroll = true };

        var grpEstilo = new GroupBox
        {
            Text = "Estilo",
            Location = new Point(20, 12),
            Size = new Size(346, 200)
        };
        string[] estilos =
        {
            "1, 2, 3, 4, 5, 6, 7, 8, 9, 10...",
            "01, 02, 03, 04, 05, 06...",
            "001, 002, 003, 004...",
            "0001, 0002, 0003...",
            "00001, 00002..."
        };
        _rbIdxEstilo = new RadioButton[estilos.Length];
        for (int i = 0; i < estilos.Length; i++)
        {
            _rbIdxEstilo[i] = new RadioButton
            {
                Text = estilos[i],
                Checked = i == 0,
                AutoSize = true,
                Location = new Point(22, 26 + i * 31)
            };
            grpEstilo.Controls.Add(_rbIdxEstilo[i]);
        }

        var grpIniciar = new GroupBox
        {
            Text = "Iniciar em",
            Location = new Point(20, 224),
            Size = new Size(346, 112)
        };
        grpIniciar.Controls.Add(new Label
        {
            Text = "Determine o índice do primeiro arquivo:",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(22, 24)
        });
        _numIdxIniciar = new NumericUpDown
        {
            Location = new Point(96, 56),
            Size = new Size(140, 24),
            Minimum = -99999,
            Maximum = 999999,
            Value = 0
        };
        grpIniciar.Controls.Add(_numIdxIniciar);

        var grpInc = new GroupBox
        {
            Text = "Incremento",
            Location = new Point(392, 12),
            Size = new Size(442, 66)
        };
        grpInc.Controls.Add(new Label
        {
            Text = "Somar ao índice anterior:",
            AutoSize = true,
            Location = new Point(20, 28)
        });
        _numIdxIncremento = new NumericUpDown
        {
            Location = new Point(196, 24),
            Size = new Size(110, 24),
            Minimum = -9999,
            Maximum = 9999,
            Value = 1
        };
        grpInc.Controls.Add(_numIdxIncremento);

        var grpPre = new GroupBox
        {
            Text = "Prefixo (antes do número)",
            Location = new Point(392, 88),
            Size = new Size(442, 118)
        };
        grpPre.Controls.Add(new Label
        {
            Text = "Inclua separadores se desejar. Use <atual> para o nome atual do arquivo.",
            Location = new Point(18, 24),
            Size = new Size(406, 32),
            ForeColor = SystemColors.GrayText
        });
        _txtIdxPrefixo = new TextBox { Location = new Point(18, 66), Size = new Size(400, 24) };
        grpPre.Controls.Add(_txtIdxPrefixo);

        var grpSuf = new GroupBox
        {
            Text = "Sufixo (depois do número)",
            Location = new Point(392, 218),
            Size = new Size(442, 118)
        };
        grpSuf.Controls.Add(new Label
        {
            Text = "Inclua separadores se desejar. Use <atual> para o nome atual do arquivo.",
            Location = new Point(18, 24),
            Size = new Size(406, 32),
            ForeColor = SystemColors.GrayText
        });
        _txtIdxSufixo = new TextBox { Location = new Point(18, 66), Size = new Size(400, 24) };
        grpSuf.Controls.Add(_txtIdxSufixo);

        var btnAplicar = MakeApplyButton(new Point(358, 354));
        btnAplicar.Click += (_, _) =>
        {
            int digits = Math.Max(0, Array.FindIndex(_rbIdxEstilo, r => r.Checked)) + 1;
            RunPreviewOperation("Padrão indexado", () =>
                RenameEngine.ApplyIndexedPattern(
                    _files, digits, (int)_numIdxIniciar.Value, (int)_numIdxIncremento.Value,
                    _txtIdxPrefixo.Text, _txtIdxSufixo.Text));
        };

        page.Controls.AddRange(new Control[] { grpEstilo, grpIniciar, grpInc, grpPre, grpSuf, btnAplicar });
        return page;
    }

    // ==================== TAB 6: MP3 ====================

    private TabPage BuildTabMp3()
    {
        var page = new TabPage("MP3") { AutoScroll = true };

        var grpOuter = new GroupBox
        {
            Text = "Renomear arquivos MP3 a partir das tags ID3 (v1 && v2)",
            Location = new Point(14, 10),
            Size = new Size(824, 384)
        };

        var grpPadrao = new GroupBox
        {
            Text = "Padrão",
            Location = new Point(28, 24),
            Size = new Size(766, 94)
        };
        _txtMp3Padrao = new TextBox
        {
            Location = new Point(18, 26),
            Size = new Size(582, 24),
            Text = "<Artista> - <Titulo>"
        };

        var menuTags = new ContextMenuStrip();
        string[] tags = { "<Titulo>", "<Artista>", "<Album>", "<Genero>", "<Ano>", "<Comentario>", "<Numero>" };
        foreach (string tag in tags)
        {
            string localTag = tag;
            menuTags.Items.Add(localTag, null, (_, _) =>
            {
                int sel = _txtMp3Padrao.SelectionStart;
                _txtMp3Padrao.Text = _txtMp3Padrao.Text.Insert(sel, localTag);
                _txtMp3Padrao.SelectionStart = sel + localTag.Length;
                _txtMp3Padrao.Focus();
            });
        }

        var btnInserirTag = new Button
        {
            Text = "Inserir Tag ▾",
            Location = new Point(616, 24),
            Size = new Size(128, 28)
        };
        btnInserirTag.Click += (_, _) => menuTags.Show(btnInserirTag, new Point(0, btnInserirTag.Height));

        grpPadrao.Controls.Add(new Label
        {
            Text = "Insira as Tags e outros caracteres estáticos. Ex.: <Numero> - <Artista> - <Titulo>",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(18, 60)
        });
        grpPadrao.Controls.AddRange(new Control[] { _txtMp3Padrao, btnInserirTag });

        var grpCond = new GroupBox
        {
            Text = "Renomear somente se",
            Location = new Point(28, 130),
            Size = new Size(360, 96)
        };
        _rbMp3Todas = new RadioButton { Text = "Todas as tags existirem no arquivo", Checked = true, AutoSize = true, Location = new Point(16, 26) };
        _rbMp3PeloMenosUma = new RadioButton { Text = "Pelo menos uma existir", AutoSize = true, Location = new Point(16, 56) };
        grpCond.Controls.AddRange(new Control[] { _rbMp3Todas, _rbMp3PeloMenosUma });

        var grpSeNao = new GroupBox
        {
            Text = "Se uma tag não existir",
            Location = new Point(406, 130),
            Size = new Size(388, 96)
        };
        _rbMp3Branco = new RadioButton { Text = "Deixar em branco", Checked = true, AutoSize = true, Location = new Point(16, 26) };
        _rbMp3Substituir = new RadioButton { Text = "Substituir por:", AutoSize = true, Location = new Point(16, 56) };
        _txtMp3TextoBranco = new TextBox { Location = new Point(140, 54), Size = new Size(224, 24), Text = "Desconhecido", Enabled = false };
        _rbMp3Substituir.CheckedChanged += (_, _) => _txtMp3TextoBranco.Enabled = _rbMp3Substituir.Checked;
        grpSeNao.Controls.AddRange(new Control[] { _rbMp3Branco, _rbMp3Substituir, _txtMp3TextoBranco });

        var grpModo = new GroupBox
        {
            Text = "Renomear / inserir",
            Location = new Point(28, 240),
            Size = new Size(766, 68)
        };
        _rbMp3Completo = new RadioButton { Text = "Renomear por completo", Checked = true, AutoSize = true, Location = new Point(18, 28) };
        _rbMp3Comeco = new RadioButton { Text = "Inserir no começo do nome", AutoSize = true, Location = new Point(260, 28) };
        _rbMp3Final = new RadioButton { Text = "Inserir no final do nome", AutoSize = true, Location = new Point(520, 28) };
        grpModo.Controls.AddRange(new Control[] { _rbMp3Completo, _rbMp3Comeco, _rbMp3Final });

        var btnAplicar = MakeApplyButton(new Point(345, 330));
        btnAplicar.Click += (_, _) =>
        {
            var mode = _rbMp3Completo.Checked ? Mp3ApplyMode.ReplaceFullName :
                       _rbMp3Comeco.Checked ? Mp3ApplyMode.InsertAtStart :
                       Mp3ApplyMode.InsertAtEnd;
            RunPreviewOperation("Tags MP3 (ID3)", () =>
                RenameEngine.ApplyMp3Pattern(
                    _files, _txtMp3Padrao.Text, _rbMp3Todas.Checked,
                    _rbMp3Substituir.Checked, _txtMp3TextoBranco.Text, mode));
        };

        grpOuter.Controls.AddRange(new Control[] { grpPadrao, grpCond, grpSeNao, grpModo, btnAplicar });
        page.Controls.Add(grpOuter);
        return page;
    }

    // ==================== TAB 7: EXPRESSÕES REGULARES ====================

    private TabPage BuildTabRegex()
    {
        var page = new TabPage("Expressões Regulares") { AutoScroll = true };

        var grpOuter = new GroupBox
        {
            Text = "Expressões Regulares (Sintaxe Perl / Boost)",
            Location = new Point(14, 10),
            Size = new Size(824, 384)
        };

        var grpExpr = new GroupBox { Text = "Expressão regular", Location = new Point(24, 24), Size = new Size(774, 66) };
        _txtRegexExpr = new TextBox { Location = new Point(14, 26), Size = new Size(742, 24), Font = new Font("Consolas", 9.5F) };
        grpExpr.Controls.Add(_txtRegexExpr);

        var grpSubs = new GroupBox { Text = "Substituir por / Formatar", Location = new Point(24, 100), Size = new Size(774, 66) };
        _txtRegexSubs = new TextBox { Location = new Point(14, 26), Size = new Size(742, 24), Font = new Font("Consolas", 9.5F) };
        grpSubs.Controls.Add(_txtRegexSubs);

        var grpOpts = new GroupBox { Text = "Opções", Location = new Point(24, 178), Size = new Size(388, 138) };
        _chkRegexPrimeira = new CheckBox { Text = "Localizar apenas a primeira ocorrência", AutoSize = true, Location = new Point(16, 24) };
        _chkRegexMenor = new CheckBox { Text = "Localizar a menor ocorrência primeiro", AutoSize = true, Location = new Point(16, 50) };
        _chkRegexManter = new CheckBox { Text = "Manter parte não localizada inalterada", Checked = true, AutoSize = true, Location = new Point(16, 76) };
        _chkRegexCase = new CheckBox { Text = "Coincidir maiúsculas e minúsculas", AutoSize = true, Location = new Point(16, 102) };
        grpOpts.Controls.AddRange(new Control[] { _chkRegexPrimeira, _chkRegexMenor, _chkRegexManter, _chkRegexCase });

        var grpFile = new GroupBox { Text = "Abrir / Salvar", Location = new Point(432, 178), Size = new Size(366, 138) };
        var btnAbrir = new Button { Text = "Abrir expressão...", Location = new Point(90, 22), Size = new Size(186, 28) };
        var btnSalvar = new Button { Text = "Salvar expressão...", Location = new Point(90, 58), Size = new Size(186, 28) };
        var btnTemplate = new Button { Text = "Carregar template...", Location = new Point(90, 94), Size = new Size(186, 28) };

        btnAbrir.Click += (_, _) => AbrirExpressao();
        btnSalvar.Click += (_, _) => SalvarExpressao();
        btnTemplate.Click += (_, _) => CarregarTemplate();
        grpFile.Controls.AddRange(new Control[] { btnAbrir, btnSalvar, btnTemplate });

        var btnAplicar = MakeApplyButton(new Point(345, 334));
        btnAplicar.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(_txtRegexExpr.Text))
            {
                MessageBox.Show(this, "Informe uma expressão regular.", "Renomear Tudo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                RunPreviewOperation("Expressão Regular", () =>
                    RenameEngine.ApplyRegex(
                        _files, _txtRegexExpr.Text, _txtRegexSubs.Text,
                        _chkRegexPrimeira.Checked, _chkRegexMenor.Checked,
                        _chkRegexManter.Checked, _chkRegexCase.Checked));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Erro na expressão regular:\n{ex.Message}", "Renomear Tudo",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        grpOuter.Controls.AddRange(new Control[] { grpExpr, grpSubs, grpOpts, grpFile, btnAplicar });
        page.Controls.Add(grpOuter);
        return page;
    }

    private static Button MakeApplyButton(Point location) => new()
    {
        Text = "Aplicar à Prévia",
        Location = location,
        Size = new Size(134, 30)
    };

    // ==================== LIVE PREVIEW WIRING & SIMULATION ====================

    private void WireLivePreviewEvents()
    {
        void HookSub(SubstituirAction action, params Control[] ctrls)
        {
            void Trigger(object? s, EventArgs e)
            {
                _lastSubstituirAction = action;
                ScheduleLivePreview();
            }
            foreach (var c in ctrls)
            {
                switch (c)
                {
                    case TextBox tb: tb.TextChanged += Trigger; tb.Enter += Trigger; break;
                    case CheckBox cb: cb.CheckedChanged += Trigger; break;
                    case RadioButton rb: rb.CheckedChanged += Trigger; rb.Click += Trigger; break;
                    case NumericUpDown nud: nud.ValueChanged += Trigger; nud.Enter += Trigger; break;
                }
            }
        }

        HookSub(SubstituirAction.ReplaceText, _txtSubLocalizar, _txtSubPor, _chkSubCase, _rbSubTodas, _rbSubPrimeira);
        HookSub(SubstituirAction.ChangeExtension, _txtExtNova);
        HookSub(SubstituirAction.ReplaceInExtension, _txtExtLocalizar, _txtExtPor);
        HookSub(SubstituirAction.ReplaceCharAt, _numCaractPos, _txtCaractPor);
        HookSub(SubstituirAction.FindAndReplaceCharAt, _numLocCaractPos, _txtLocCaractFind, _txtLocCaractPor);
        HookSub(SubstituirAction.ChangeCase, _rbCaseModes.Cast<Control>().ToArray());

        // Tab Inserir
        void TriggerSimple(object? s, EventArgs e) => ScheduleLivePreview();
        _rbInsPrefixo.CheckedChanged += TriggerSimple;
        _rbInsSufixo.CheckedChanged += TriggerSimple;
        _rbInsPosicao.CheckedChanged += TriggerSimple;
        _numInsPosicao.ValueChanged += TriggerSimple;
        _txtInsTexto.TextChanged += TriggerSimple;
        foreach (var rb in _rbInsConteudo) { rb.CheckedChanged += TriggerSimple; rb.Click += TriggerSimple; }

        // Tab Eliminar
        void HookElim(EliminarAction action, params Control[] ctrls)
        {
            void Trigger(object? s, EventArgs e)
            {
                _lastEliminarAction = action;
                ScheduleLivePreview();
            }
            foreach (var c in ctrls)
            {
                switch (c)
                {
                    case TextBox tb: tb.TextChanged += Trigger; tb.Enter += Trigger; break;
                    case RadioButton rb: rb.CheckedChanged += Trigger; rb.Click += Trigger; break;
                    case NumericUpDown nud: nud.ValueChanged += Trigger; nud.Enter += Trigger; break;
                }
            }
        }
        HookElim(EliminarAction.Subsequence, _rbElimIniPos, _rbElimIniChar, _numElimIniPos, _txtElimIniChar,
            _rbElimFimTotal, _rbElimFimPos, _rbElimFimChar, _numElimFimPos, _txtElimFimChar);
        HookElim(EliminarAction.Special, _rbElimEspecial.Cast<Control>().ToArray());

        // Tab Padrão indexado
        foreach (var rb in _rbIdxEstilo) { rb.CheckedChanged += TriggerSimple; rb.Click += TriggerSimple; }
        _numIdxIniciar.ValueChanged += TriggerSimple;
        _numIdxIncremento.ValueChanged += TriggerSimple;
        _txtIdxPrefixo.TextChanged += TriggerSimple;
        _txtIdxSufixo.TextChanged += TriggerSimple;

        // Tab MP3
        _txtMp3Padrao.TextChanged += TriggerSimple;
        _rbMp3Todas.CheckedChanged += TriggerSimple;
        _rbMp3PeloMenosUma.CheckedChanged += TriggerSimple;
        _rbMp3Branco.CheckedChanged += TriggerSimple;
        _rbMp3Substituir.CheckedChanged += TriggerSimple;
        _txtMp3TextoBranco.TextChanged += TriggerSimple;
        _rbMp3Completo.CheckedChanged += TriggerSimple;
        _rbMp3Comeco.CheckedChanged += TriggerSimple;
        _rbMp3Final.CheckedChanged += TriggerSimple;

        // Tab Regex
        _txtRegexExpr.TextChanged += TriggerSimple;
        _txtRegexSubs.TextChanged += TriggerSimple;
        _chkRegexPrimeira.CheckedChanged += TriggerSimple;
        _chkRegexMenor.CheckedChanged += TriggerSimple;
        _chkRegexManter.CheckedChanged += TriggerSimple;
        _chkRegexCase.CheckedChanged += TriggerSimple;
    }

    private void ScheduleLivePreview()
    {
        if (!_chkLivePreview.Checked || _files.Count == 0) return;
        _livePreviewArmed = true;
        _liveTimer.Stop();
        _liveTimer.Start();
    }

    /// <summary>
    /// Simula a regra configurada na aba ativa sobre clones dos arquivos,
    /// sem alterar o estado real nem a pilha de desfazer.
    /// </summary>
    private (List<FileItem> Items, bool IsSimulated, string? SimError) ComputeDisplayItems()
    {
        if (!_chkLivePreview.Checked || !_livePreviewArmed || _files.Count == 0 || _tabs.SelectedTab == _tabArquivos)
            return (_files, false, null);

        var clones = _files.Select(f => f.CloneForSimulation()).ToList();

        try
        {
            if (_tabs.SelectedTab == _tabSubstituir)
            {
                switch (_lastSubstituirAction)
                {
                    case SubstituirAction.ReplaceText:
                        RenameEngine.ReplaceText(clones, _txtSubLocalizar.Text, _txtSubPor.Text, _chkSubCase.Checked, _rbSubPrimeira.Checked);
                        break;
                    case SubstituirAction.ChangeExtension:
                        if (!string.IsNullOrEmpty(_txtExtNova.Text))
                            RenameEngine.ChangeExtension(clones, _txtExtNova.Text);
                        break;
                    case SubstituirAction.ReplaceInExtension:
                        RenameEngine.ReplaceInExtension(clones, _txtExtLocalizar.Text, _txtExtPor.Text);
                        break;
                    case SubstituirAction.ReplaceCharAt:
                        if (!string.IsNullOrEmpty(_txtCaractPor.Text))
                            RenameEngine.ReplaceCharAt(clones, (int)_numCaractPos.Value, _txtCaractPor.Text);
                        break;
                    case SubstituirAction.FindAndReplaceCharAt:
                        RenameEngine.FindAndReplaceCharAt(clones, (int)_numLocCaractPos.Value, _txtLocCaractFind.Text, _txtLocCaractPor.Text);
                        break;
                    case SubstituirAction.ChangeCase:
                        int idx = Array.FindIndex(_rbCaseModes, r => r.Checked);
                        RenameEngine.ChangeCase(clones, (CaseTransformMode)Math.Max(0, idx), _stopList);
                        break;
                }
            }
            else if (_tabs.SelectedTab == _tabInserir)
            {
                var posMode = _rbInsPrefixo.Checked ? InsertPositionMode.Prefix :
                              _rbInsSufixo.Checked ? InsertPositionMode.Suffix :
                              InsertPositionMode.SpecificPosition;
                int contentIdx = Array.FindIndex(_rbInsConteudo, r => r.Checked);
                RenameEngine.InsertText(clones, posMode, (int)_numInsPosicao.Value,
                    (InsertContentMode)Math.Max(0, contentIdx), _txtInsTexto.Text);
            }
            else if (_tabs.SelectedTab == _tabEliminar)
            {
                if (_lastEliminarAction == EliminarAction.Subsequence)
                {
                    var iniMode = _rbElimIniPos.Checked ? DeleteStartMode.SpecificPosition : DeleteStartMode.PositionOfChar;
                    var fimMode = _rbElimFimTotal.Checked ? DeleteEndMode.UntilEnd :
                                  _rbElimFimPos.Checked ? DeleteEndMode.SpecificPosition :
                                  DeleteEndMode.PositionOfChar;
                    RenameEngine.DeleteSubsequence(clones, iniMode, (int)_numElimIniPos.Value, _txtElimIniChar.Text,
                        fimMode, (int)_numElimFimPos.Value, _txtElimFimChar.Text);
                }
                else if (_lastEliminarAction == EliminarAction.Special)
                {
                    int idx = Array.FindIndex(_rbElimEspecial, r => r.Checked);
                    RenameEngine.DeleteSpecial(clones, (DeleteSpecialMode)Math.Max(0, idx));
                }
            }
            else if (_tabs.SelectedTab == _tabIndexado)
            {
                int digits = Math.Max(0, Array.FindIndex(_rbIdxEstilo, r => r.Checked)) + 1;
                RenameEngine.ApplyIndexedPattern(clones, digits, (int)_numIdxIniciar.Value,
                    (int)_numIdxIncremento.Value, _txtIdxPrefixo.Text, _txtIdxSufixo.Text);
            }
            else if (_tabs.SelectedTab == _tabMp3)
            {
                var mode = _rbMp3Completo.Checked ? Mp3ApplyMode.ReplaceFullName :
                           _rbMp3Comeco.Checked ? Mp3ApplyMode.InsertAtStart :
                           Mp3ApplyMode.InsertAtEnd;
                RenameEngine.ApplyMp3Pattern(clones, _txtMp3Padrao.Text, _rbMp3Todas.Checked,
                    _rbMp3Substituir.Checked, _txtMp3TextoBranco.Text, mode);
            }
            else if (_tabs.SelectedTab == _tabRegex)
            {
                if (!string.IsNullOrEmpty(_txtRegexExpr.Text))
                {
                    RenameEngine.ApplyRegex(clones, _txtRegexExpr.Text, _txtRegexSubs.Text,
                        _chkRegexPrimeira.Checked, _chkRegexMenor.Checked,
                        _chkRegexManter.Checked, _chkRegexCase.Checked);
                }
            }
        }
        catch (Exception ex)
        {
            return (_files, false, ex.Message);
        }

        return (clones, true, null);
    }

    // ==================== FILE MANAGEMENT & DRAG-DROP ====================

    private void WireDragAndDrop()
    {
        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
                e.Effect = DragDropEffects.Copy;
        };

        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] dropped)
                AddPaths(dropped);
        };
    }

    private void IncluirArquivos()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Selecione os Arquivos...",
            Filter = "Todos os Arquivos|*.*",
            Multiselect = true
        };
        if (!string.IsNullOrEmpty(_lastFolder) && Directory.Exists(_lastFolder))
            ofd.InitialDirectory = _lastFolder;

        if (ofd.ShowDialog(this) == DialogResult.OK && ofd.FileNames.Length > 0)
        {
            _lastFolder = Path.GetDirectoryName(ofd.FileNames[0]);
            AddPaths(ofd.FileNames);
        }
    }

    private void IncluirPastas()
    {
        using var dlg = new FormPastas(_lastFolder);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _lastFolder = dlg.SelectedFolder;
            var found = dlg.EnumerateMatchingFiles();
            AddPaths(found);
        }
    }

    private void AddPaths(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(_files.Select(f => f.FullPath), StringComparer.OrdinalIgnoreCase);
        int added = 0;

        foreach (string raw in paths)
        {
            if (File.Exists(raw))
            {
                string full = Path.GetFullPath(raw);
                if (existing.Add(full))
                {
                    _files.Add(new FileItem(full));
                    added++;
                }
            }
            else if (Directory.Exists(raw))
            {
                foreach (string file in Directory.EnumerateFiles(raw))
                {
                    string full = Path.GetFullPath(file);
                    if (existing.Add(full))
                    {
                        _files.Add(new FileItem(full));
                        added++;
                    }
                }
            }
        }

        if (added > 0)
        {
            _undoStack.Clear();
            RefreshAllViews();
            SetStatus($"{added} arquivo(s) adicionado(s). Total: {_files.Count} arquivo(s).");
        }
        else
        {
            SetStatus("Nenhum arquivo novo foi adicionado.");
        }
    }

    private void MoverSelecionados(int delta)
    {
        if (_lvArquivos.SelectedIndices.Count == 0) return;

        var indices = _lvArquivos.SelectedIndices.Cast<int>().OrderBy(i => i).ToList();
        if (delta < 0 && indices[0] == 0) return;
        if (delta > 0 && indices[^1] == _files.Count - 1) return;

        var newSelection = new List<int>();
        if (delta < 0)
        {
            foreach (int idx in indices)
            {
                (_files[idx], _files[idx - 1]) = (_files[idx - 1], _files[idx]);
                newSelection.Add(idx - 1);
            }
        }
        else
        {
            for (int k = indices.Count - 1; k >= 0; k--)
            {
                int idx = indices[k];
                (_files[idx], _files[idx + 1]) = (_files[idx + 1], _files[idx]);
                newSelection.Add(idx + 1);
            }
        }

        _undoStack.Clear();
        RefreshAllViews();
        foreach (int idx in newSelection)
            _lvArquivos.Items[idx].Selected = true;
        _lvArquivos.Focus();
    }

    private void RemoverSelecionados()
    {
        if (_lvArquivos.SelectedIndices.Count == 0) return;
        var toRemove = _lvArquivos.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
        foreach (int idx in toRemove)
            _files.RemoveAt(idx);

        _undoStack.Clear();
        RefreshAllViews();
        SetStatus($"{toRemove.Count} arquivo(s) removido(s) da lista.");
    }

    private void LimparTudo()
    {
        if (_files.Count == 0) return;
        _files.Clear();
        _undoStack.Clear();
        _livePreviewArmed = false;
        RefreshAllViews();
        SetStatus("Lista limpa.");
    }

    private void SortByColumn(int column)
    {
        if (_files.Count <= 1) return;
        if (_sortColumn == column) _sortAscending = !_sortAscending;
        else { _sortColumn = column; _sortAscending = true; }

        _rbOrdemAsc.Checked = _sortAscending;
        _rbOrdemDesc.Checked = !_sortAscending;
        ApplySort();
    }

    private void AplicarOrdenacaoRadio()
    {
        if (_files.Count <= 1) return;

        if (_rbOrdemAleatoria.Checked)
        {
            var rng = Random.Shared;
            for (int i = _files.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (_files[i], _files[j]) = (_files[j], _files[i]);
            }
            _undoStack.Clear();
            RefreshAllViews();
            SetStatus("Arquivos embaralhados aleatoriamente.");
            return;
        }

        _sortAscending = _rbOrdemAsc.Checked;
        if (_sortColumn < 0) _sortColumn = 0;
        ApplySort();
    }

    private void ApplySort()
    {
        Comparison<FileItem> cmp = _sortColumn switch
        {
            1 => (a, b) => string.Compare(a.OriginalExtension, b.OriginalExtension, StringComparison.CurrentCultureIgnoreCase),
            2 => (a, b) => a.LastWriteTime.CompareTo(b.LastWriteTime),
            3 => (a, b) => a.SizeBytes.CompareTo(b.SizeBytes),
            4 => (a, b) => string.Compare(a.Directory, b.Directory, StringComparison.CurrentCultureIgnoreCase),
            _ => (a, b) => string.Compare(a.OriginalName, b.OriginalName, StringComparison.CurrentCultureIgnoreCase)
        };

        _files.Sort((a, b) => _sortAscending ? cmp(a, b) : cmp(b, a));
        _undoStack.Clear();
        RefreshAllViews();
    }

    // ==================== PREVIEW OPERATIONS & UNDO ====================

    private void PushUndoSnapshot()
    {
        var snap = _files.Select(f => new PreviewSnapshotItem(f.NewName, f.NewExtension)).ToArray();
        _undoStack.Push(snap);
        _btnDesfazerPrevia.Enabled = true;
    }

    private void RunPreviewOperation(string operationName, Func<int> operation)
    {
        if (_files.Count == 0)
        {
            MessageBox.Show(this, "Inclua primeiro os arquivos que deseja renomear.",
                "Renomear Tudo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        PushUndoSnapshot();
        int affected = operation();
        if (affected == 0 && _undoStack.Count > 0)
        {
            _undoStack.Pop();
            _btnDesfazerPrevia.Enabled = _undoStack.Count > 0;
        }

        // Desarma simulação após confirmar para não duplicar visualmente a regra recém-aplicada;
        // permanece na MESMA aba (sem troca de tela!)
        _livePreviewArmed = false;
        RefreshPreviewGrid(keepSelection: true);
        SetStatus($"{operationName}: {affected} arquivo(s) confirmado(s) na prévia.");
    }

    private void DesfazerUltimaAlteracao()
    {
        if (_undoStack.Count == 0) return;
        var snap = _undoStack.Pop();
        if (snap.Length == _files.Count)
        {
            for (int i = 0; i < _files.Count; i++)
            {
                _files[i].NewName = snap[i].NewName;
                _files[i].NewExtension = snap[i].NewExtension;
            }
        }
        _livePreviewArmed = false;
        _btnDesfazerPrevia.Enabled = _undoStack.Count > 0;
        RefreshPreviewGrid(keepSelection: true);
        SetStatus("Última alteração na prévia desfeita.");
    }

    private void RestaurarOriginais()
    {
        if (_files.Count == 0) return;
        PushUndoSnapshot();
        foreach (var f in _files)
            f.RestoreOriginal();
        _livePreviewArmed = false;
        RefreshPreviewGrid(keepSelection: true);
        SetStatus("Nomes originais restaurados na prévia.");
    }

    // ==================== APPLY TO DISK (STAYS OPEN!) ====================

    private void AplicarAlteracoesNoDisco()
    {
        if (_files.Count == 0)
        {
            MessageBox.Show(this, "Não há arquivos na lista.", "Renomear Tudo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Se houver uma simulação ao vivo ativa com alterações não confirmadas, pergunta se deseja incluí-la
        var (displayItems, isSimulated, simError) = ComputeDisplayItems();
        if (isSimulated && simError == null)
        {
            int simOnlyCount = 0;
            for (int i = 0; i < _files.Count; i++)
            {
                if (!string.Equals(_files[i].NewFileName, displayItems[i].NewFileName, StringComparison.Ordinal))
                    simOnlyCount++;
            }

            if (simOnlyCount > 0)
            {
                var ask = MessageBox.Show(
                    this,
                    $"Há {simOnlyCount} arquivo(s) com alterações na pré-visualização ao vivo (em azul) ainda não confirmadas em 'Aplicar à Prévia'.\n\n" +
                    "Deseja incluir essas alterações ao renomear no disco?",
                    "Pré-visualização ao vivo",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (ask == DialogResult.Cancel) return;
                if (ask == DialogResult.Yes)
                {
                    PushUndoSnapshot();
                    for (int i = 0; i < _files.Count; i++)
                    {
                        _files[i].NewName = displayItems[i].NewName;
                        _files[i].NewExtension = displayItems[i].NewExtension;
                    }
                    _livePreviewArmed = false;
                    RefreshPreviewGrid(keepSelection: true);
                }
            }
        }

        int changedCount = _files.Count(f => f.HasChanged);
        if (changedCount == 0)
        {
            MessageBox.Show(this,
                "Nenhuma alteração pendente na prévia para aplicar.",
                "Renomear Tudo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var conflicts = RenameEngine.FindConflictIndices(_files);
        if (conflicts.Count > 0)
        {
            var res = MessageBox.Show(
                this,
                $"Foram detectados {conflicts.Count} arquivo(s) com nome inválido ou duplicado (destacados em vermelho na Prévia).\n\n" +
                "Deseja continuar mesmo assim (os itens com conflito serão ignorados e listados ao final)?",
                "Conflitos detectados",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (res != DialogResult.Yes) return;
        }

        _progressBar.Value = 0;
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            if (p.Total > 0)
                _progressBar.Value = Math.Clamp((int)(p.Done * 100.0 / p.Total), 0, 100);
        });

        var result = RenameEngine.ExecuteBatchRename(_files, progress);
        _progressBar.Value = 100;

        if (result.AppliedPairs.Count > 0)
        {
            _lastDiskBatch = result.AppliedPairs;
            _btnDesfazerDisco.Enabled = true;
        }

        _undoStack.Clear();
        _livePreviewArmed = false;

        if (_chkLimparAposAplicar.Checked && result.Errors.Count == 0)
        {
            _files.Clear();
        }

        RefreshAllViews();
        SetStatus($"Concluído: {result.Succeeded} de {result.TotalChanged} arquivo(s) renomeado(s). Pronto para o próximo lote!");

        using var dlg = new DialogoConfirmacao(result);
        dlg.ShowDialog(this);
        _progressBar.Value = 0;
    }

    private void DesfazerUltimoLoteNoDisco()
    {
        if (_lastDiskBatch.Count == 0) return;

        var confirm = MessageBox.Show(
            this,
            $"Deseja reverter em disco a última renomeação ({_lastDiskBatch.Count} arquivo(s))?",
            "Desfazer renomeação no disco",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        var result = RenameEngine.UndoDiskRename(_lastDiskBatch, _files);
        _lastDiskBatch = new List<DiskRenamePair>();
        _btnDesfazerDisco.Enabled = false;
        _undoStack.Clear();
        _livePreviewArmed = false;
        RefreshAllViews();

        SetStatus($"Desfeito no disco: {result.Succeeded} de {result.TotalChanged} arquivo(s) restaurado(s).");
        using var dlg = new DialogoConfirmacao(result, "Renomeação Desfeita!");
        dlg.ShowDialog(this);
    }

    // ==================== REGEX TEMPLATES & LISTING ====================

    private string GetTemplatesDir() => Path.Combine(AppContext.BaseDirectory, "Templates");

    private void AbrirExpressao()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Selecione o arquivo de expressão regular",
            Filter = "Arquivos de Expressão Regular (*.rgx)|*.rgx|Todos os arquivos (*.*)|*.*",
            InitialDirectory = Directory.Exists(GetTemplatesDir()) ? GetTemplatesDir() : AppContext.BaseDirectory
        };
        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            try { ApplyTemplateToUi(RegexTemplate.LoadFromFile(ofd.FileName)); }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Erro ao abrir arquivo:\n{ex.Message}", "Renomear Tudo", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void SalvarExpressao()
    {
        using var sfd = new SaveFileDialog
        {
            Title = "Entre com o nome do arquivo",
            Filter = "Arquivos de Expressão Regular (*.rgx)|*.rgx",
            InitialDirectory = Directory.Exists(GetTemplatesDir()) ? GetTemplatesDir() : AppContext.BaseDirectory
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            var tpl = new RegexTemplate
            {
                Expressao = _txtRegexExpr.Text,
                SubstituirPor = _txtRegexSubs.Text,
                LocalizarApenasPrimeira = _chkRegexPrimeira.Checked,
                LocalizarMenorOcorrencia = _chkRegexMenor.Checked,
                ManterRestoInalterado = _chkRegexManter.Checked,
                CaseSensitive = _chkRegexCase.Checked,
                Descricao = Path.GetFileNameWithoutExtension(sfd.FileName)
            };
            tpl.SaveToFile(sfd.FileName);
            SetStatus($"Expressão salva em {Path.GetFileName(sfd.FileName)}.");
        }
    }

    private void CarregarTemplate()
    {
        using var dlg = new FormTemplates(GetTemplatesDir());
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedTemplate != null)
        {
            ApplyTemplateToUi(dlg.SelectedTemplate);
            SetStatus($"Template carregado: {dlg.SelectedTemplate.Name} ({dlg.SelectedTemplate.Descricao})");
        }
    }

    private void ApplyTemplateToUi(RegexTemplate tpl)
    {
        _txtRegexExpr.Text = tpl.Expressao;
        _txtRegexSubs.Text = tpl.SubstituirPor;
        _chkRegexPrimeira.Checked = tpl.LocalizarApenasPrimeira;
        _chkRegexMenor.Checked = tpl.LocalizarMenorOcorrencia;
        _chkRegexManter.Checked = tpl.ManterRestoInalterado;
        _chkRegexCase.Checked = tpl.CaseSensitive;
        ScheduleLivePreview();
    }

    private void GerarListagem()
    {
        if (_files.Count == 0)
        {
            MessageBox.Show(this, "Não há arquivos selecionados para listar.", "Renomear Tudo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var tipoDlg = new DialogoTipoListagem();
        if (tipoDlg.ShowDialog(this) != DialogResult.OK) return;

        var sb = new StringBuilder();
        foreach (var f in _files)
        {
            string line = tipoDlg.SelectedStyle switch
            {
                ListingStyle.FullPath => f.FullPath,
                ListingStyle.NameAndExtension => f.OriginalFileName,
                ListingStyle.NameOnly => f.OriginalName,
                _ => f.FullPath
            };
            sb.AppendLine(line);
        }

        using var listForm = new FormListagem(sb.ToString());
        listForm.ShowDialog(this);
    }

    // ==================== VIEW REFRESH ====================

    private void RefreshAllViews()
    {
        RefreshFilesListView();
        RefreshPreviewGrid();
    }

    private void RefreshFilesListView()
    {
        _lvArquivos.BeginUpdate();
        _lvArquivos.Items.Clear();

        foreach (var f in _files)
        {
            var lvi = new ListViewItem(f.OriginalName);
            lvi.SubItems.Add(f.OriginalExtension);
            lvi.SubItems.Add(f.LastWriteTime.ToString("dd/MM/yyyy HH:mm"));
            lvi.SubItems.Add(Math.Max(1, (f.SizeBytes + 1023) / 1024).ToString("N0"));
            lvi.SubItems.Add(f.Directory);
            _lvArquivos.Items.Add(lvi);
        }

        _lvArquivos.EndUpdate();
        _lblTotalArquivos.Text = $"Total: {_files.Count} Arquivo(s)";
    }

    private void RefreshPreviewGrid(bool keepSelection = false)
    {
        int prevRow = keepSelection && _gridPrevia.CurrentCell != null ? _gridPrevia.CurrentCell.RowIndex : -1;
        int prevCol = keepSelection && _gridPrevia.CurrentCell != null ? _gridPrevia.CurrentCell.ColumnIndex : 1;
        int firstDisplayed = keepSelection && _gridPrevia.FirstDisplayedScrollingRowIndex >= 0
            ? _gridPrevia.FirstDisplayedScrollingRowIndex : -1;

        var (displayItems, isSimulated, simError) = ComputeDisplayItems();

        _suppressPreviewCellEvent = true;
        _gridPrevia.Rows.Clear();

        var conflicts = RenameEngine.FindConflictIndices(displayItems);
        int confirmedCount = 0;
        int simulatedDiffCount = 0;

        for (int i = 0; i < displayItems.Count; i++)
        {
            var disp = displayItems[i];
            var real = _files[i];
            bool isConflict = conflicts.Contains(i);
            bool confirmedChanged = real.HasChanged;
            bool simChanged = isSimulated && !string.Equals(real.NewFileName, disp.NewFileName, StringComparison.Ordinal);

            if (confirmedChanged) confirmedCount++;
            if (simChanged) simulatedDiffCount++;

            string status = isConflict
                ? (disp.HasInvalidName ? "Nome inválido" : "Duplicado")
                : simChanged ? "Ao vivo"
                : confirmedChanged ? "Confirmado"
                : "Sem alteração";

            int r = _gridPrevia.Rows.Add(disp.OriginalFileName, disp.NewName, disp.NewExtension, status);
            var row = _gridPrevia.Rows[r];

            if (isConflict)
            {
                row.DefaultCellStyle.BackColor = Color.FromArgb(255, 228, 228);
                row.DefaultCellStyle.ForeColor = Color.DarkRed;
            }
            else if (simChanged)
            {
                row.DefaultCellStyle.BackColor = Color.FromArgb(228, 241, 255);
                row.DefaultCellStyle.ForeColor = Color.FromArgb(16, 78, 148);
            }
            else if (confirmedChanged)
            {
                row.DefaultCellStyle.BackColor = Color.FromArgb(232, 248, 236);
                row.DefaultCellStyle.ForeColor = Color.FromArgb(14, 85, 45);
            }
        }

        _suppressPreviewCellEvent = false;

        if (simError != null)
        {
            _lblPreviaHeader.Text = "Visualização / Prévia (expressão incompleta)";
        }
        else if (simulatedDiffCount > 0)
        {
            _lblPreviaHeader.Text = $"Visualização / Prévia ({confirmedCount} conf. • {simulatedDiffCount} ao vivo)";
        }
        else if (confirmedCount > 0)
        {
            _lblPreviaHeader.Text = $"Visualização / Prévia ({confirmedCount} alterado(s))";
        }
        else
        {
            _lblPreviaHeader.Text = "Visualização / Prévia";
        }

        _btnDesfazerPrevia.Enabled = _undoStack.Count > 0;

        if (firstDisplayed >= 0 && firstDisplayed < _gridPrevia.Rows.Count)
            _gridPrevia.FirstDisplayedScrollingRowIndex = firstDisplayed;
        if (prevRow >= 0 && prevRow < _gridPrevia.Rows.Count)
            _gridPrevia.CurrentCell = _gridPrevia.Rows[prevRow].Cells[Math.Clamp(prevCol, 0, 3)];

        UpdateSelectedPreviewLabels(displayItems);
    }

    private void UpdateSelectedPreviewLabels(List<FileItem>? displayItems = null)
    {
        var list = displayItems ?? _files;
        int idx = _gridPrevia.CurrentCell?.RowIndex ?? -1;
        if (idx >= 0 && idx < list.Count)
        {
            _lblNomeOriginal.Text = $"Nome original : {list[idx].OriginalFileName}";
            _lblNomeNovo.Text = $"Novo nome     : {list[idx].NewFileName}";
        }
        else
        {
            _lblNomeOriginal.Text = "Nome original :";
            _lblNomeNovo.Text = "Novo nome     :";
        }
    }

    private void SetStatus(string text) => _lblStatus.Text = text;
}
