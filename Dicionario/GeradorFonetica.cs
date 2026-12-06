using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using ThuUmVoiceController.Configuracao;

namespace ThuUmVoiceController.Dicionario;

/// <summary>
/// Um shout do cadastro (Shouts.json): nome e lista de palavras, em qualquer quantidade.
/// FormId é o id do shout no jogo (ex.: "00013E07"), usado para o plugin achar o shout exato.
/// </summary>
public sealed record CadastroShout(string Shout, List<string> Palavras, string? FormId = null);

/// <summary>Uma chave fonética gerada para um shout em um nível (1 = primeira palavra, 2 = duas, 3 = todas).</summary>
public sealed record EntradaFonetica(string Shout, int Nivel, List<string> Chaves, List<string>? Palavras = null);

/// <summary>Arquivo gerado (Fonetica.json).</summary>
public sealed record ArquivoFonetica(DateTime GeradoEm, int TotalEntradas, List<EntradaFonetica> Entradas);

/// <summary>
/// Gera Fonetica.json ao iniciar o programa, a partir de Shouts.json (cadastro) e VariantesPalavras.json.
/// Para cada shout e cada nível (N1, N2, N3), monta todas as combinações das variantes das palavras
/// e grava cada combinação sem espaços, em minúsculas. Assim "fus rodah" e "fus ro dah" caem na mesma chave.
/// </summary>
public static class GeradorFonetica
{
    /// <summary>Limite de chaves por entrada, para o produto cartesiano não explodir com muitas variantes.</summary>
    public const int LimiteChavesPorEntrada = 5000;

    private static readonly Regex NaoLetraNumero = new("[^a-z0-9]", RegexOptions.Compiled);

    /// <summary>
    /// Lê Shouts.json e VariantesPalavras.json da pasta base, junta os aprendizados e grava Fonetica.json
    /// na pasta de aprendizado (gravável), ver <see cref="PastasDados"/>.
    /// </summary>
    public static ArquivoFonetica GerarArquivo(string pastaBase)
    {
        var cadastro = CarregarCadastro(Path.Combine(pastaBase, "Shouts.json"));
        var variantes = CarregarVariantes(Path.Combine(pastaBase, "VariantesPalavras.json"));

        // Aprendizados do usuário entram junto com as variantes de fábrica.
        foreach (var (palavra, grafias) in AprendizadoVariantes.Carregar())
        {
            if (!variantes.TryGetValue(palavra, out var lista))
            {
                variantes[palavra] = lista = new List<string>();
            }
            lista.AddRange(grafias.Where(g => !lista.Contains(g)));
        }

        var arquivo = Montar(cadastro, variantes, AprendizadoSinonimos.Carregar());
        ArquivoJson.Gravar(Path.Combine(PastasDados.Aprendizado, "Fonetica.json"), arquivo);
        return arquivo;
    }

    public static List<CadastroShout> CarregarCadastro(string caminho)
    {
        var lista = JsonSerializer.Deserialize<List<CadastroShout>>(File.ReadAllText(caminho), ArquivoJson.LeituraFlexivel);
        return lista ?? new List<CadastroShout>();
    }

    /// <summary>Lê as variantes. Chaves que começam com "_" (notas) são ignoradas.</summary>
    public static Dictionary<string, List<string>> CarregarVariantes(string caminho)
    {
        var resultado = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(File.ReadAllText(caminho));

        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Name.StartsWith('_') || prop.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var lista = prop.Value.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => Normalizar(e.GetString()!))
                .Where(s => s.Length > 0)
                .ToList();
            resultado[Normalizar(prop.Name)] = lista;
        }

        return resultado;
    }

    /// <summary>Monta as entradas de N3, N2 e N1 para cada shout do cadastro.</summary>
    private static ArquivoFonetica Montar(
        IEnumerable<CadastroShout> cadastro,
        IReadOnlyDictionary<string, List<string>> variantes,
        IEnumerable<SinonimoFrase>? sinonimos = null)
    {
        var entradas = new List<EntradaFonetica>();

        foreach (CadastroShout shout in cadastro)
        {
            // Palavras originais (com maiúsculas), para mostrar ao usuário.
            var originais = shout.Palavras.Where(p => Normalizar(p).Length > 0).ToList();
            var palavras = originais.Select(Normalizar).ToList();

            for (int nivel = 1; nivel <= palavras.Count; nivel++)
            {
                var opcoesPorPalavra = palavras.Take(nivel)
                    .Select(p => OpcoesDe(p, variantes))
                    .ToList();

                var chaves = Combinar(opcoesPorPalavra).Distinct().Take(LimiteChavesPorEntrada).ToList();
                entradas.Add(new EntradaFonetica(shout.Shout, nivel, chaves, originais.Take(nivel).ToList()));
            }
        }

        // Sinônimos de sequências ensinados pelo usuário: cada grafia é uma chave completa.
        foreach (SinonimoFrase sinonimo in sinonimos ?? Enumerable.Empty<SinonimoFrase>())
        {
            var chaves = sinonimo.Grafias
                .Select(Normalizar)
                .Where(g => g.Length > 0)
                .Distinct()
                .ToList();
            if (chaves.Count > 0)
            {
                entradas.Add(new EntradaFonetica(sinonimo.Shout, sinonimo.Palavras.Count, chaves, sinonimo.Palavras.ToList()));
            }
        }

        return new ArquivoFonetica(DateTime.Now, entradas.Count, entradas);
    }

    /// <summary>A própria palavra mais as variantes cadastradas para ela.</summary>
    private static List<string> OpcoesDe(string palavra, IReadOnlyDictionary<string, List<string>> variantes)
    {
        var opcoes = new List<string> { palavra };
        if (variantes.TryGetValue(palavra, out var extras))
        {
            opcoes.AddRange(extras);
        }
        return opcoes.Distinct().ToList();
    }

    /// <summary>Produto cartesiano das opções, concatenando sem espaço.</summary>
    private static IEnumerable<string> Combinar(List<List<string>> opcoesPorPalavra)
    {
        IEnumerable<string> atual = new[] { "" };
        foreach (List<string> opcoes in opcoesPorPalavra)
        {
            atual = atual.SelectMany(prefixo => opcoes.Select(o => prefixo + o));
        }
        return atual;
    }

    /// <summary>Minúsculas, só letras e números. Assim "Fus", "fus" e "Kyne's" viram chaves limpas.</summary>
    public static string Normalizar(string texto) =>
        NaoLetraNumero.Replace(texto.ToLowerInvariant(), "");
}
