namespace RenomearTudo.Forms;

public enum ListingStyle
{
    FullPath,
    NameAndExtension,
    NameOnly
}

public sealed class DialogoTipoListagem : Form
{
    private readonly RadioButton _rbCaminho;
    private readonly RadioButton _rbNomeExt;
    private readonly RadioButton _rbSomenteNome;

    public ListingStyle SelectedStyle =>
        _rbCaminho.Checked ? ListingStyle.FullPath :
        _rbNomeExt.Checked ? ListingStyle.NameAndExtension :
        ListingStyle.NameOnly;

    public DialogoTipoListagem()
    {
        Text = "Gerar Listagem";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(410, 200);
        Font = new Font("Segoe UI", 9F);

        var grpOrigem = new GroupBox
        {
            Text = "Origem",
            Location = new Point(14, 14),
            Size = new Size(176, 122)
        };
        var rbOrigem = new RadioButton
        {
            Text = "Arquivos selecionados",
            Checked = true,
            AutoSize = true,
            Location = new Point(14, 34)
        };
        grpOrigem.Controls.Add(rbOrigem);

        var grpListar = new GroupBox
        {
            Text = "Listar",
            Location = new Point(202, 14),
            Size = new Size(194, 122)
        };
        _rbCaminho = new RadioButton { Text = "Caminho completo", Checked = true, AutoSize = true, Location = new Point(14, 28) };
        _rbNomeExt = new RadioButton { Text = "Nome e extensão", AutoSize = true, Location = new Point(14, 56) };
        _rbSomenteNome = new RadioButton { Text = "Somente nome", AutoSize = true, Location = new Point(14, 84) };
        grpListar.Controls.AddRange(new Control[] { _rbCaminho, _rbNomeExt, _rbSomenteNome });

        var btnCancelar = new Button
        {
            Text = "&Cancelar",
            Location = new Point(214, 152),
            Size = new Size(88, 30),
            DialogResult = DialogResult.Cancel
        };

        var btnOk = new Button
        {
            Text = "&OK",
            Location = new Point(308, 152),
            Size = new Size(88, 30),
            DialogResult = DialogResult.OK
        };

        Controls.AddRange(new Control[] { grpOrigem, grpListar, btnCancelar, btnOk });
        AcceptButton = btnOk;
        CancelButton = btnCancelar;
    }
}

public sealed class FormListagem : Form
{
    public FormListagem(string content)
    {
        Text = "Listagem";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(660, 440);
        MinimumSize = new Size(480, 320);
        Font = new Font("Segoe UI", 9F);

        var txt = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 9.5F),
            BackColor = SystemColors.Window,
            Text = content,
            Dock = DockStyle.Fill
        };

        var pnlBottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(10, 9, 10, 9)
        };

        var btnOk = new Button { Text = "&OK", Size = new Size(88, 30), DialogResult = DialogResult.OK };
        var btnSalvar = new Button { Text = "&Salvar...", Size = new Size(96, 30) };
        var btnCopiar = new Button { Text = "&Copiar", Size = new Size(92, 30) };

        btnCopiar.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(txt.Text))
                Clipboard.SetText(txt.Text);
        };

        btnSalvar.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Salvar listagem",
                Filter = "Arquivos de texto (*.txt)|*.txt|Todos os arquivos (*.*)|*.*",
                FileName = "listagem.txt"
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                File.WriteAllText(sfd.FileName, txt.Text, System.Text.Encoding.UTF8);
            }
        };

        pnlBottom.Controls.AddRange(new Control[] { btnOk, btnSalvar, btnCopiar });

        var pnlMain = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 10, 10, 0) };
        pnlMain.Controls.Add(txt);

        Controls.Add(pnlMain);
        Controls.Add(pnlBottom);
        AcceptButton = btnOk;
        CancelButton = btnOk;
    }
}
