namespace RenomearTudo.Forms;

public sealed class FormPastas : Form
{
    private readonly TextBox _txtPasta;
    private readonly TextBox _txtExtensao;
    private readonly CheckBox _chkSubpastas;
    private readonly CheckBox _chkSistema;
    private readonly CheckBox _chkOculto;

    public string SelectedFolder => _txtPasta.Text.Trim();
    public string ExtensionFilter => string.IsNullOrWhiteSpace(_txtExtensao.Text) ? "*" : _txtExtensao.Text.Trim();
    public bool IncludeSubfolders => _chkSubpastas.Checked;
    public bool IncludeSystemFiles => _chkSistema.Checked;
    public bool IncludeHiddenFiles => _chkOculto.Checked;

    public FormPastas(string? initialFolder = null)
    {
        Text = "Incluir Pastas";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 265);
        Font = new Font("Segoe UI", 9F);

        var grpPasta = new GroupBox
        {
            Text = "Selecione a Pasta",
            Location = new Point(14, 12),
            Size = new Size(492, 82)
        };

        _txtPasta = new TextBox
        {
            Location = new Point(14, 30),
            Size = new Size(368, 25),
            Text = !string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder)
                ? initialFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        var btnProcurar = new Button
        {
            Text = "Procurar...",
            Location = new Point(390, 29),
            Size = new Size(88, 27)
        };
        btnProcurar.Click += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog
            {
                Description = "Selecione a pasta com os arquivos a renomear",
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(_txtPasta.Text) ? _txtPasta.Text : string.Empty
            };
            if (fbd.ShowDialog(this) == DialogResult.OK)
                _txtPasta.Text = fbd.SelectedPath;
        };

        grpPasta.Controls.Add(_txtPasta);
        grpPasta.Controls.Add(btnProcurar);

        var grpExt = new GroupBox
        {
            Text = "Extensão",
            Location = new Point(14, 104),
            Size = new Size(165, 62)
        };

        var lblAsterisco = new Label
        {
            Text = "*.",
            AutoSize = true,
            Location = new Point(18, 28)
        };

        _txtExtensao = new TextBox
        {
            Text = "*",
            Location = new Point(38, 25),
            Size = new Size(108, 25)
        };

        var tt = new ToolTip();
        tt.SetToolTip(_txtExtensao, "Use * para todas ou separe várias por ponto e vírgula (ex: jpg;png)");

        grpExt.Controls.Add(lblAsterisco);
        grpExt.Controls.Add(_txtExtensao);

        _chkSubpastas = new CheckBox
        {
            Text = "Incluir Subpastas (recursivo)",
            AutoSize = true,
            Location = new Point(18, 178)
        };

        var grpAtrib = new GroupBox
        {
            Text = "Atributos",
            Location = new Point(194, 104),
            Size = new Size(312, 98)
        };

        _chkSistema = new CheckBox
        {
            Text = "Incluir arquivos de Sistema",
            AutoSize = true,
            Location = new Point(16, 28)
        };

        _chkOculto = new CheckBox
        {
            Text = "Incluir arquivos Ocultos",
            AutoSize = true,
            Location = new Point(16, 56)
        };

        grpAtrib.Controls.Add(_chkSistema);
        grpAtrib.Controls.Add(_chkOculto);

        var btnOk = new Button
        {
            Text = "&OK",
            Location = new Point(324, 222),
            Size = new Size(88, 30),
            DialogResult = DialogResult.None
        };
        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(SelectedFolder) || !Directory.Exists(SelectedFolder))
            {
                MessageBox.Show(this, "A pasta informada não existe. Selecione uma pasta válida.",
                    "Renomear Tudo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnCancelar = new Button
        {
            Text = "&Cancelar",
            Location = new Point(418, 222),
            Size = new Size(88, 30),
            DialogResult = DialogResult.Cancel
        };

        Controls.AddRange(new Control[] { grpPasta, grpExt, _chkSubpastas, grpAtrib, btnOk, btnCancelar });
        AcceptButton = btnOk;
        CancelButton = btnCancelar;
    }

    public List<string> EnumerateMatchingFiles()
    {
        var results = new List<string>();
        if (!Directory.Exists(SelectedFolder)) return results;

        var extensions = ExtensionFilter
            .Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim().TrimStart('*').TrimStart('.'))
            .Where(e => !string.IsNullOrEmpty(e))
            .ToArray();

        bool matchAll = extensions.Length == 0 || extensions.Any(e => e == "*");

        var opts = new EnumerationOptions
        {
            RecurseSubdirectories = IncludeSubfolders,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        if (!IncludeHiddenFiles) opts.AttributesToSkip |= FileAttributes.Hidden;
        if (!IncludeSystemFiles) opts.AttributesToSkip |= FileAttributes.System;

        foreach (string path in Directory.EnumerateFiles(SelectedFolder, "*", opts))
        {
            if (matchAll)
            {
                results.Add(path);
            }
            else
            {
                string ext = Path.GetExtension(path).TrimStart('.');
                if (extensions.Any(e => ext.Equals(e, StringComparison.OrdinalIgnoreCase)))
                    results.Add(path);
            }
        }

        return results;
    }
}
