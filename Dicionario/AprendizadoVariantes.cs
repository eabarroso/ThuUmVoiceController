using System.IO;
using ThuUmVoiceController.Configuracao;

namespace ThuUmVoiceController.Dicionario;

/// <summary>
/// Variantes que o próprio usuário ensinou, em VariantesAprendidas.json na pasta de aprendizado (ver <see cref="PastasDados"/>).
/// </summary>
public static class AprendizadoVariantes
{
    private static readonly object Sincronia = new();

    public static string Caminho => Path.Combine(PastasDados.Aprendizado, "VariantesAprendidas.json");

    /// <summary>Lê os aprendizados (palavra normalizada → grafias). Vazio se o arquivo não existir.</summary>
    public static Dictionary<string, List<string>> Carregar()
    {
        lock (Sincronia)
        {
            var lido = ArquivoJson.Ler<Dictionary<string, List<string>>>(Caminho);
            return new Dictionary<string, List<string>>(lido ?? new(), StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Adiciona grafias à palavra. Ignora grafias já existentes.</summary>
    public static void Adicionar(string palavra, IEnumerable<string> grafias)
    {
        lock (Sincronia)
        {
            var dados = Carregar();
            string chave = GeradorFonetica.Normalizar(palavra);
            if (!dados.TryGetValue(chave, out var lista))
            {
                dados[chave] = lista = new List<string>();
            }

            foreach (string g in grafias.Select(GeradorFonetica.Normalizar).Where(g => g.Length > 0))
            {
                if (!lista.Contains(g))
                {
                    lista.Add(g);
                }
            }

            Salvar(dados);
        }
    }

    /// <summary>Remove uma grafia aprendida de uma palavra.</summary>
    public static void Remover(string palavra, string grafia)
    {
        lock (Sincronia)
        {
            var dados = Carregar();
            string chave = GeradorFonetica.Normalizar(palavra);
            if (dados.TryGetValue(chave, out var lista))
            {
                lista.Remove(GeradorFonetica.Normalizar(grafia));
                if (lista.Count == 0)
                {
                    dados.Remove(chave);
                }
            }
            Salvar(dados);
        }
    }

    /// <summary>
    /// Grafias que já pertencem a outra palavra, no cadastro, nas variantes de fábrica ou nos aprendizados.
    /// Devolve uma mensagem por conflito.
    /// </summary>
    public static List<string> Conflitos(string palavra, IEnumerable<string> grafias, string pastaDicionario)
    {
        string alvo = GeradorFonetica.Normalizar(palavra);
        var donos = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void Registrar(string grafia, string dono)
        {
            if (!donos.TryGetValue(grafia, out var set))
            {
                donos[grafia] = set = new HashSet<string>(StringComparer.Ordinal);
            }
            set.Add(dono);
        }

        foreach (CadastroShout shout in GeradorFonetica.CarregarCadastro(Path.Combine(pastaDicionario, "Shouts.json")))
        {
            foreach (string p in shout.Palavras)
            {
                string n = GeradorFonetica.Normalizar(p);
                Registrar(n, n);
            }
        }

        var fabrica = GeradorFonetica.CarregarVariantes(Path.Combine(pastaDicionario, "VariantesPalavras.json"));
        foreach (var (dono, lista) in fabrica)
        {
            foreach (string g in lista)
            {
                Registrar(g, dono);
            }
        }

        foreach (var (dono, lista) in Carregar())
        {
            foreach (string g in lista)
            {
                Registrar(g, dono);
            }
        }

        var conflitos = new List<string>();
        foreach (string g in grafias.Select(GeradorFonetica.Normalizar).Where(g => g.Length > 0).Distinct())
        {
            if (donos.TryGetValue(g, out var set))
            {
                var outras = set.Where(d => d != alvo).OrderBy(d => d, StringComparer.Ordinal).ToList();
                if (outras.Count > 0)
                {
                    conflitos.Add($"\"{g}\" já é usado por: {string.Join(", ", outras)}");
                }
            }
        }
        return conflitos;
    }

    private static void Salvar(Dictionary<string, List<string>> dados)
    {
        ArquivoJson.Gravar(Caminho, dados);
    }
}
