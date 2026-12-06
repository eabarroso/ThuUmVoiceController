namespace ThuUmVoiceController.Controles;

/// <summary>Auxiliares de layout compartilhados pelas telas.</summary>
public static class Ui
{
    /// <summary>Rótulo alinhado à esquerda, com a mesma margem usada nas caixas ao lado.</summary>
    public static Label Rotulo(string texto) =>
        new() { Text = texto, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 0) };
}
