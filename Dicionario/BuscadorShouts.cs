using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ThuUmVoiceController.Configuracao;

namespace ThuUmVoiceController.Dicionario;

/// <summary>
/// Um shout candidato.
/// <see cref="Exata"/>: a chave bateu exatamente.
/// <see cref="Palavras"/>: as palavras do shout que a chave cobre (ex.: "Wuld Nah").
/// </summary>
public sealed record Candidato(string Shout, double Pontuacao, bool Exata, string Palavras);

/// <summary>
/// Resultado da busca.
/// <see cref="Melhores"/>: candidatos acima do limiar (mais de um se houver empate).
/// <see cref="Top"/>: os 5 primeiros do ranking, mesmo abaixo do limiar (para diagnóstico).
/// <see cref="TempoMs"/>: tempo gasto na busca.
/// </summary>
public sealed record ResultadoBusca(
    string Ouvido,
    IReadOnlyList<Candidato> Melhores,
    IReadOnlyList<Candidato> Top,
    double TempoMs);

/// <summary>
/// Procura o texto reconhecido no Fonetica.json. Compara com todas as chaves de todos os shouts
/// e usa similaridade (1 - distância de edição / tamanho maior). Aceita acima de <see cref="LimiarSimilaridade"/>.
/// </summary>
public sealed class BuscadorShouts
{
    /// <summary>Similaridade mínima (0 a 1) para considerar um shout parecido.</summary>
    public const double LimiarSimilaridade = 0.70;

    /// <summary>Diferença de pontuação abaixo da qual dois shouts são considerados empatados.</summary>
    private const double Tolerancia = 0.0001;

    private readonly List<(string Chave, string Shout, string Palavras)> _chaves = new();
    private int _tamanhoMaximo;

    public static BuscadorShouts Carregar(string pastaDicionario)
    {
        ArquivoFonetica arquivo = JsonSerializer.Deserialize<ArquivoFonetica>(
                File.ReadAllText(Path.Combine(pastaDicionario, "Fonetica.json")), ArquivoJson.LeituraFlexivel)
            ?? throw new InvalidDataException("Fonetica.json vazio ou inválido.");

        var buscador = new BuscadorShouts();
        foreach (EntradaFonetica entrada in arquivo.Entradas)
        {
            string palavras = entrada.Palavras is { Count: > 0 } ? string.Join(" ", entrada.Palavras) : "";
            foreach (string chave in entrada.Chaves)
            {
                buscador._chaves.Add((chave, entrada.Shout, palavras));
                buscador._tamanhoMaximo = Math.Max(buscador._tamanhoMaximo, chave.Length);
            }
        }
        return buscador;
    }

    public ResultadoBusca Buscar(string texto)
    {
        var cronometro = Stopwatch.StartNew();
        string ouvido = GeradorFonetica.Normalizar(texto);

        if (ouvido.Length == 0)
        {
            return new ResultadoBusca(ouvido, Array.Empty<Candidato>(), Array.Empty<Candidato>(),
                cronometro.Elapsed.TotalMilliseconds);
        }

        // Buffers da distância de edição, reaproveitados entre as chaves.
        var anterior = new int[_tamanhoMaximo + 1];
        var atual = new int[_tamanhoMaximo + 1];

        // Melhor pontuação de cada shout, considerando todas as suas chaves.
        var melhorPorShout = new Dictionary<string, (double Pontuacao, bool Exata, string Palavras)>(StringComparer.Ordinal);
        foreach (var (chave, shout, palavras) in _chaves)
        {
            double pontuacao;
            if (chave == ouvido)
            {
                pontuacao = 1.0;
            }
            else
            {
                int maior = Math.Max(ouvido.Length, chave.Length);

                // A distância de edição é pelo menos a diferença de tamanho: esse é o teto da pontuação.
                // Se o teto não supera o que o shout já tem, a distância nem precisa ser calculada.
                double teto = 1.0 - (double)Math.Abs(ouvido.Length - chave.Length) / maior;
                if (melhorPorShout.TryGetValue(shout, out var ja) && teto <= ja.Pontuacao)
                {
                    continue;
                }

                pontuacao = 1.0 - (double)Distancia(ouvido, chave, anterior, atual) / maior;
            }

            if (!melhorPorShout.TryGetValue(shout, out var atualShout) || pontuacao > atualShout.Pontuacao)
            {
                melhorPorShout[shout] = (pontuacao, chave == ouvido, palavras);
            }
        }

        var ranking = melhorPorShout
            .Select(kv => new Candidato(kv.Key, kv.Value.Pontuacao, kv.Value.Exata, kv.Value.Palavras))
            .OrderByDescending(c => c.Pontuacao)
            .ThenBy(c => c.Shout, StringComparer.Ordinal)
            .ToList();

        var top = ranking.Take(5).ToList();
        var acima = ranking.Where(c => c.Pontuacao >= LimiarSimilaridade).ToList();

        if (acima.Count == 0)
        {
            return new ResultadoBusca(ouvido, Array.Empty<Candidato>(), top, cronometro.Elapsed.TotalMilliseconds);
        }

        // Só os que empataram com o melhor (se houver mais de um, o popup mostra todos).
        double topo = acima[0].Pontuacao;
        var empatados = acima.Where(c => topo - c.Pontuacao <= Tolerancia).ToList();
        return new ResultadoBusca(ouvido, empatados, top, cronometro.Elapsed.TotalMilliseconds);
    }

    /// <summary>Distância de Levenshtein com duas linhas. Os buffers precisam ter pelo menos b.Length + 1 posições.</summary>
    private static int Distancia(string a, string b, int[] anterior, int[] atual)
    {
        for (int j = 0; j <= b.Length; j++)
        {
            anterior[j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            atual[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int custo = a[i - 1] == b[j - 1] ? 0 : 1;
                atual[j] = Math.Min(Math.Min(atual[j - 1] + 1, anterior[j] + 1), anterior[j - 1] + custo);
            }
            (anterior, atual) = (atual, anterior);
        }

        return anterior[b.Length];
    }
}
