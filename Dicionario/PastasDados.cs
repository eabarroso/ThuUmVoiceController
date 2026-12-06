using System.IO;

namespace ThuUmVoiceController.Dicionario;

/// <summary>
/// Define onde ficam os dados do dicionário.
/// - Base (somente leitura, vai junto com o pacote): <c>Dicionario\</c> ao lado do executável
///   (Shouts.json, VariantesPalavras.json).
/// - Aprendizado (gravável): <c>Aprendizados\</c> ao lado do executável, com reserva em
///   %AppData%\ThuUmVoiceController\ caso a pasta do programa não permita gravação
///   (ex.: instalado em Program Files ou em pasta protegida pelo gerenciador de mods).
///   Guarda VariantesAprendidas.json, SinonimosAprendidos.json e Fonetica.json.
/// </summary>
public static class PastasDados
{
    private static readonly Lazy<string> _aprendizado = new(EscolherPastaAprendizado);

    /// <summary>Pasta dos dados base do pacote. Nunca é escrita pelo programa.</summary>
    public static string Base => Path.Combine(AppContext.BaseDirectory, "Dicionario");

    /// <summary>Pasta onde o programa grava aprendizados e o Fonetica.json.</summary>
    public static string Aprendizado => _aprendizado.Value;

    private static string EscolherPastaAprendizado()
    {
        string aoLado = Path.Combine(AppContext.BaseDirectory, "Aprendizados");
        if (PodeGravar(aoLado))
        {
            return aoLado;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ThuUmVoiceController");
    }

    /// <summary>Testa de verdade: cria a pasta e um arquivo de teste. Permissões podem falhar sem exceção clara.</summary>
    private static bool PodeGravar(string pasta)
    {
        try
        {
            Directory.CreateDirectory(pasta);
            string teste = Path.Combine(pasta, ".teste_gravacao");
            File.WriteAllText(teste, "");
            File.Delete(teste);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
