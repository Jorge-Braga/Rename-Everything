using RenomearTudo.Core;

namespace RenomearTudo.Forms;

public sealed class DialogoConfirmacao : Form
{
    public DialogoConfirmacao(BatchRenameResult result, string titulo = "Processo Concluído!")
    {
        Text = titulo;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, result.Errors.Count > 0 ? 290 : 165);
        Font = new Font("Segoe UI", 9F);

        var lblHeader = new Label
        {
            Text = "Renomear Tudo",
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 90, 157),
            AutoSize = true,
            Location = new Point(20, 16)
        };

        var lblMsg = new Label
        {
            Text = $"{result.Succeeded} de {result.TotalChanged} arquivo(s) foram renomeados com sucesso.",
            AutoSize = true,
            Location = new Point(22, 54),
            Font = new Font("Segoe UI", 9.5F)
        };

        var lblTip = new Label
        {
            Text = "O programa permanecerá aberto para o próximo lote.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Location = new Point(22, 78)
        };

        Controls.AddRange(new Control[] { lblHeader, lblMsg, lblTip });

        int okTop = 118;

        if (result.Errors.Count > 0)
        {
            var lblErros = new Label
            {
                Text = "Os seguintes arquivos não puderam ser renomeados:",
                AutoSize = true,
                ForeColor = Color.Firebrick,
                Location = new Point(22, 106)
            };

            var txtErros = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(22, 128),
                Size = new Size(416, 108),
                BackColor = SystemColors.Window,
                Text = string.Join(Environment.NewLine, result.Errors)
            };

            Controls.Add(lblErros);
            Controls.Add(txtErros);
            okTop = 248;
        }

        var btnOk = new Button
        {
            Text = "&OK",
            Location = new Point(186, okTop),
            Size = new Size(88, 30),
            DialogResult = DialogResult.OK
        };
        Controls.Add(btnOk);
        AcceptButton = btnOk;
        CancelButton = btnOk;
    }
}

public sealed class FormAbout : Form
{
    public FormAbout()
    {
        Text = "Sobre o Rename Everything";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(470, 275);
        Font = new Font("Segoe UI", 9F);

        var lblTitle = new Label
        {
            Text = "Rename Everything",
            Font = new Font("Segoe UI", 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 90, 157),
            AutoSize = true,
            Location = new Point(24, 16)
        };

        var lblVer = new Label
        {
            Text = "Versão 3.0.0 — Renomear Tudo (Edição Moderna em C# / .NET 8)",
            AutoSize = true,
            Location = new Point(26, 50),
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
        };

        var lblDesc = new Label
        {
            Text = "Projeto independente mantido por Jorge Braga e desenvolvido com\n" +
                   "o auxílio de Antigravity (Google DeepMind).\n\n" +
                   "Inspirado no clássico freeware Renomear Tudo (v2.0, 2004–2006),\n" +
                   "originalmente criado por Daniel Saraiva Leite (sem vínculo oficial).\n\n" +
                   "Licença: Sempre livre e gratuito para uso não-comercial.\n" +
                   "Uso comercial permitido somente mediante autorização expressa.",
            Location = new Point(26, 80),
            Size = new Size(424, 140)
        };

        var btnOk = new Button
        {
            Text = "&OK",
            Location = new Point(190, 230),
            Size = new Size(88, 30),
            DialogResult = DialogResult.OK
        };

        Controls.AddRange(new Control[] { lblTitle, lblVer, lblDesc, btnOk });
        AcceptButton = btnOk;
        CancelButton = btnOk;
    }
}
