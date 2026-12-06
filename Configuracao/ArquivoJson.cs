using System.IO;
using System.Text.Json;

namespace ThuUmVoiceController.Configuracao;

/// <summary>Leitura e gravação de arquivos JSON usados pelo programa (ajustes, aprendizados, configurações).</summary>
public static class ArquivoJson
{
    /// <summary>Opções de leitura que ignoram maiúsculas/minúsculas nos nomes das propriedades.</summary>
    public static readonly JsonSerializerOptions LeituraFlexivel = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonSerializerOptions Escrita = new() { WriteIndented = true };

    /// <summary>Lê e converte o arquivo. Devolve null se ele não existir.</summary>
    public static T? Ler<T>(string caminho, JsonSerializerOptions? opcoes = null) where T : class =>
        File.Exists(caminho) ? JsonSerializer.Deserialize<T>(File.ReadAllText(caminho), opcoes) : null;

    /// <summary>Grava o valor com indentação, criando a pasta se preciso.</summary>
    public static void Gravar<T>(string caminho, T valor)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllText(caminho, JsonSerializer.Serialize(valor, Escrita));
    }
}
