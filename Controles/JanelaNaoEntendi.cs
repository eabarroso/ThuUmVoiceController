namespace ThuUmVoiceController.Controles;

/// <summary>Aviso quando nenhum shout foi encontrado, com a opção de ensinar a grafia ouvida.</summary>
public sealed class JanelaNaoEntendi : Form
{
    public JanelaNaoEntendi(string ouvido)
    {
        Text = "Reconhecimento";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(420, 150);

        var texto = new Label
        {
            Text = $"Ouvi: \"{ouvido}\"\n\nNão encontrei nenhum shout parecido.\nQuer ensinar essa grafia a um shout?",
            Location = new Point(16, 16),
            AutoSize = true,
            MaximumSize = new Size(388, 0),
        };

        var ensinar = new Button { Text = "Ensinar", DialogResult = DialogResult.Yes, Size = new Size(90, 30), Location = new Point(230, 104) };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(90, 30), Location = new Point(326, 104) };

        Controls.Add(texto);
        Controls.Add(ensinar);
        Controls.Add(ok);
        AcceptButton = ok;
        CancelButton = ok;
    }
}
