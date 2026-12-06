using System.IO;
using System.Text;

namespace ThuUmVoiceController.Dicionario;

/// <summary>
/// Grava cada tentativa de reconhecimento em logs\reconhecimento.log, ao lado do executável:
/// o que o motor ouviu, o que entendeu, a similaridade e o tempo de busca.
/// </summary>
public static class LogReconhecimento
{
    private static readonly object Sincronia = new();

    private static string Caminho =>Path.Combine(AppContext.BaseDirectory, "logs", "reconhecimento.log");

    public static void Registrar(string motor, string ouviu, ResultadoBusca resultado)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] motor={motor}");
        sb.AppendLine($"  ouviu:        \"{ouviu}\"");
        sb.AppendLine($"  normalizado:  {resultado.Ouvido}");
        sb.AppendLine($"  tempo_busca:  {resultado.TempoMs:F2} ms");

        if (resultado.Melhores.Count == 0)
        {
            sb.AppendLine($"  entendeu:     (nenhum acima de {BuscadorShouts.LimiarSimilaridade:P0})");
        }
        else
        {
            sb.AppendLine("  entendeu:     " + string.Join(" | ", resultado.Melhores.Select(Descrever)));
        }

        sb.AppendLine("  top 5:");
        foreach (Candidato c in resultado.Top)
        {
            sb.AppendLine($"    {c.Shout,-22} {c.Pontuacao,7:P1}{(c.Exata ? "  (exata)" : "")}");
        }
        sb.AppendLine();

        Gravar(sb.ToString());
    }

    /// <summary>Registra uma tentativa quando o dicionário não está carregado.</summary>
    public static void RegistrarSemDicionario(string motor, string ouviu)
    {
        Gravar($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] motor={motor}\n" +
               $"  ouviu:        \"{ouviu}\"\n" +
               "  entendeu:     (dicionário não carregado)\n\n");
    }

    /// <summary>Registra um aprendizado feito pelo usuário.</summary>
    public static void RegistrarAprendizado(string shout, IEnumerable<string> palavras, IEnumerable<string> grafias)
    {
        Gravar($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] APRENDIZADO\n" +
               $"  shout:        {shout}\n" +
               $"  palavras:     {string.Join(" ", palavras)}\n" +
               $"  grafias:      {string.Join(", ", grafias)}\n\n");
    }

    private static string Descrever(Candidato c) =>
        c.Exata ? $"{c.Shout} {c.Pontuacao:P1} (exata)" : $"{c.Shout} {c.Pontuacao:P1}";

    private static void Gravar(string texto)
    {
        lock (Sincronia)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Caminho)!);
            File.AppendAllText(Caminho, texto, Encoding.UTF8);
        }
    }
}
