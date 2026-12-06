using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ThuUmVoiceController.Jogo;

/// <summary>
/// Envia o nome do shout reconhecido ao plugin SKSE do Skyrim, por UDP no próprio computador.
/// Se o jogo não estiver rodando, o envio simplesmente não tem destino e é ignorado.
/// </summary>
public sealed class EnviadorShout : IDisposable
{
    /// <summary>Mesma porta usada pelo plugin (ThuUmShout, em SkyrimPlugin\src\main.cpp).</summary>
    public const int Porta = 52331;

    private readonly UdpClient _udp = new();
    private readonly IPEndPoint _destino = new(IPAddress.Loopback, Porta);

    /// <summary>
    /// Envia o shout no nível indicado (1 a 3): o plugin segura o Z pelo tempo desse nível.
    /// Com formId, envia o id do shout ("NIVEL2:ID:00013E07"), que o plugin acha sem depender do nome.
    /// Sem formId, envia o nome ("NIVEL2:Fus Ro Dah").
    /// </summary>
    public void Enviar(string shout, string? formId, int nivel)
    {
        string alvo = string.IsNullOrWhiteSpace(formId) ? shout : $"ID:{formId}";
        byte[] dados = Encoding.UTF8.GetBytes($"NIVEL{nivel}:{alvo}");
        try
        {
            _udp.Send(dados, dados.Length, _destino);
        }
        catch (SocketException)
        {
            // Sem o jogo rodando, o Windows recusa o envio. Não é erro do reconhecimento.
        }
    }

    public void Dispose() => _udp.Dispose();
}
