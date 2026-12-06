using System.IO;
using ThuUmVoiceController.Configuracao;

namespace ThuUmVoiceController.Dicionario;

/// <summary>Sinônimo de uma sequência de palavras de um shout (ex.: "woodnah" = Wuld + Nah de Whirlwind Sprint).</summary>
public sealed record SinonimoFrase(string Shout, List<string> Palavras, List<string> Grafias);

/// <summary>
/// Sinônimos de sequências de palavras ensinados pelo usuário, em SinonimosAprendidos.json na pasta de aprendizado (ver <see cref="PastasDados"/>).
/// Cada grafia vira uma chave completa do shout, no nível igual ao número de palavras escolhidas.
/// </summary>
public static class AprendizadoSinonimos
{
    private static readonly object Sincronia = new();

    public static string Caminho => Path.Combine(PastasDados.Aprendizado, "SinonimosAprendidos.json");

    public static List<SinonimoFrase> Carregar()
    {
        lock (Sincronia)
        {
            return ArquivoJson.Ler<List<SinonimoFrase>>(Caminho) ?? new List<SinonimoFrase>();
        }
    }

    /// <summary>Adiciona grafias para a sequência de palavras de um shout. Ignora grafias repetidas.</summary>
    public static void Adicionar(string shout, IReadOnlyList<string> palavras, IEnumerable<string> grafias)
    {
        lock (Sincronia)
        {
            var dados = Carregar();
            SinonimoFrase? existente = dados.FirstOrDefault(s => MesmaSequencia(s, shout, palavras));
            if (existente is null)
            {
                existente = new SinonimoFrase(shout, palavras.ToList(), new List<string>());
                dados.Add(existente);
            }

            foreach (string g in grafias.Select(GeradorFonetica.Normalizar).Where(g => g.Length > 0))
            {
                if (!existente.Grafias.Contains(g))
                {
                    existente.Grafias.Add(g);
                }
            }

            Salvar(dados);
        }
    }

    public static void RemoverGrafia(string shout, IReadOnlyList<string> palavras, string grafia)
    {
        lock (Sincronia)
        {
            var dados = Carregar();
            SinonimoFrase? existente = dados.FirstOrDefault(s => MesmaSequencia(s, shout, palavras));
            if (existente is not null)
            {
                existente.Grafias.Remove(GeradorFonetica.Normalizar(grafia));
                if (existente.Grafias.Count == 0)
                {
                    dados.Remove(existente);
                }
            }
            Salvar(dados);
        }
    }

    private static bool MesmaSequencia(SinonimoFrase s, string shout, IReadOnlyList<string> palavras) =>
        s.Shout == shout && s.Palavras.SequenceEqual(palavras);

    private static void Salvar(List<SinonimoFrase> dados)
    {
        ArquivoJson.Gravar(Caminho, dados);
    }
}
