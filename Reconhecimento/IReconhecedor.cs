namespace ThuUmVoiceController.Reconhecimento;

/// <summary>Contrato comum dos motores de reconhecimento (sherpa-onnx e Whisper).</summary>
public interface IReconhecedor : IDisposable
{
    /// <summary>Nome exibido na tela.</summary>
    string Nome { get; }

    /// <summary>Texto reconhecido a cada fim de fala. Disparado em thread de fundo.</summary>
    event EventHandler<string>? FalaReconhecida;

    /// <summary>Limiar (dBFS) para o motor considerar que há fala. Usado só pelos motores que segmentam por nível.</summary>
    double LimiarDb { get; set; }

    /// <summary>Recebe um bloco mono 16 kHz, já com ganho. Não deve bloquear a captura.</summary>
    void Enfileirar(float[] amostras);
}
