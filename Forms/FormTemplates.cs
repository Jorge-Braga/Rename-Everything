using RenomearTudo.Core;

namespace RenomearTudo.Forms;

public sealed class FormTemplates : Form
{
    private readonly ListView _list;
    public RegexTemplate? SelectedTemplate { get; private set; }

    public FormTemplates(string templatesDir)
    {
        Text = "Expressões Regulares - Templates";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 320);
        Font = new Font("Segoe UI", 9F);

        _list = new ListView
        {
            Location = new Point(12, 12),
            Size = new Size(496, 254),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false
        };
        _list.Columns.Add("Template", 150);
        _list.Columns.Add("Descrição", 330);

        if (Directory.Exists(templatesDir))
        {
            foreach (string file in Directory.GetFiles(templatesDir, "*.rgx").OrderBy(f => f))
            {
                try
                {
                    var tpl = RegexTemplate.LoadFromFile(file);
                    var item = new ListViewItem(tpl.Name);
                    item.SubItems.Add(tpl.Descricao);
                    item.Tag = tpl;
                    _list.Items.Add(item);
                }
                catch
                {
                    // Ignora template malformado
                }
            }
        }

        _list.DoubleClick += (_, _) => ConfirmSelection();

        var btnCancelar = new Button
        {
            Text = "&Cancelar",
            Location = new Point(316, 278),
            Size = new Size(92, 30),
            DialogResult = DialogResult.Cancel
        };

        var btnSelecionar = new Button
        {
            Text = "&Selecionar",
            Location = new Point(416, 278),
            Size = new Size(92, 30)
        };
        btnSelecionar.Click += (_, _) => ConfirmSelection();

        Controls.AddRange(new Control[] { _list, btnCancelar, btnSelecionar });
        AcceptButton = btnSelecionar;
        CancelButton = btnCancelar;
    }

    private void ConfirmSelection()
    {
        if (_list.SelectedItems.Count == 0) return;
        SelectedTemplate = _list.SelectedItems[0].Tag as RegexTemplate;
        DialogResult = DialogResult.OK;
        Close();
    }
}
