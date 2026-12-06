# Thu'um Voice Controller

Fale os shouts do Skyrim Special Edition e o grito sai no jogo.

O projeto tem duas partes:

1. **Aplicativo Windows (C# / .NET 9 / WinForms):** ouve o microfone, reconhece a fala e decide qual shout foi dito.
2. **Plugin SKSE (C++ / CommonLibSSE-NG):** roda dentro do Skyrim, recebe o shout do aplicativo e o executa no jogo, com som, animação, efeito e cooldown.

Os dois se comunicam por UDP, no próprio computador (`127.0.0.1`, porta `52331`).

---

## Como funciona

```
Microfone -> Reconhecimento de voz -> Busca no dicionário de shouts -> Envio UDP -> Plugin SKSE -> Skyrim
```

1. O app captura o áudio pelo microfone (WASAPI ou MME) e aplica filtros: anti-chiado, passa-alta e redução de ruído.
2. O reconhecedor transcreve a fala. Há dois motores:
   - **Whisper (base, inglês)**, via Whisper.net. Pode usar as palavras do dicionário como dica de vocabulário.
   - **sherpa-onnx (streaming, inglês)**, um modelo leve em tempo real.
3. A transcrição é comparada com as palavras de cada shout por similaridade (distância de edição). Só vale acima de **70%**.
4. Se houver **um único** candidato acima do limiar, o app envia o shout ao jogo. Se houver **empate**, nada é executado e o resultado aparece só na barra de status.
5. O **nível** do shout vem do número de palavras ouvidas (1 a 3). No jogo, o nível define por quanto tempo a tecla Z fica pressionada, igual a segurar o Z de verdade.

---

## Estrutura do repositório

```
ThuUmVoiceController/
├── ThuUmVoiceController.csproj  Projeto do aplicativo (C#)
├── *.cs, Audio/, Configuracao/, Controles/, Dicionario/, Jogo/, Reconhecimento/
├── config/                      sherpa.json e whisper.json
├── Dicionario/Shouts.json       Cadastro dos shouts (palavras e FormId)
├── Aprendizados/                Aprendizados do usuário e Fonetica.json
├── modelos/                     Modelos de reconhecimento (NÃO versionados, ver abaixo)
├── SkyrimPlugin/                Plugin SKSE em C++
│   ├── src/main.cpp
│   ├── CMakeLists.txt
│   ├── vcpkg.json
│   └── extern/CommonLibSSE-NG/  Submódulo (biblioteca de acesso ao Skyrim)
└── pacote/                      Pacote da mod e instruções de instalação
    ├── ThuUmShout_mod.zip
    └── instalacao/              instalacao.html, instalacao.txt, manual de aprendizagem
```

---

## Requisitos

**Para usar:**
- Windows 10 ou 11.
- Skyrim Special Edition **1.7.104** (Anniversary Edition).
- SKSE64 para essa versão.
- Address Library for SKSE Plugins para essa versão (fornece `versionlib-1-7-104-0.bin`).
- Microfone.

**Para compilar:**
- Visual Studio 2022, com as cargas de trabalho **Desenvolvimento para desktop com C++** e **Desenvolvimento de desktop com .NET**.
- .NET 9 SDK.
- CMake 3.21 ou mais recente (o Visual Studio já inclui uma cópia).
- Git, com suporte a submódulos.
- vcpkg (gerenciador de bibliotecas C++), instalado à parte, como descrito abaixo.

---

## Obter o código

```powershell
git clone --recurse-submodules https://github.com/eabarroso/ThuUmVoiceController.git
cd ThuUmVoiceController
```

Se você clonou sem `--recurse-submodules`, baixe o submódulo depois:

```powershell
git submodule update --init --recursive
```

O submódulo `SkyrimPlugin/extern/CommonLibSSE-NG` aponta para o repositório oficial (alandtse/CommonLibSSE-NG) na versão 16.13.0.

---

## Modelos de reconhecimento

Os modelos não estão no repositório, por causa do tamanho. Baixe-os e coloque na pasta `modelos`, na raiz do projeto:

```
modelos\ggml-base.bin                                   (Whisper base, cerca de 141 MB)
modelos\sherpa-onnx-streaming-zipformer-en-2023-06-26\  (modelo sherpa-onnx em inglês)
```

Dentro da pasta do sherpa devem estar os arquivos `bpe.model`, `tokens.txt`, `encoder-...int8.onnx`, `decoder-...int8.onnx` e `joiner-...int8.onnx`, com os nomes que estão em `config/sherpa.json`.

Sem os modelos, o app abre, mas não reconhece a fala.

---

## Compilar o aplicativo (C#)

Na raiz do repositório:

```powershell
dotnet build -c Release
```

Para gerar a versão distribuível, com o runtime incluído (não exige .NET instalado):

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -o pacote\app\ThuUmVoiceController
```

O `.csproj` já exclui `SkyrimPlugin` e `pacote` da compilação.

---

## Compilar o plugin (C++)

### 1. Instalar o vcpkg (uma vez)

```powershell
git clone https://github.com/microsoft/vcpkg C:\vcpkg
C:\vcpkg\bootstrap-vcpkg.bat
```

As dependências (`fmt`, `spdlog`, `simpleini` etc.) são baixadas automaticamente pelo manifesto `SkyrimPlugin\vcpkg.json` na primeira configuração.

### 2. Configurar e compilar

Use o **Terminal de Desenvolvedor para VS 2022** (ou rode `vcvars64.bat` antes) e, na pasta `SkyrimPlugin`:

```powershell
cd SkyrimPlugin
cmake -B build -G "NMake Makefiles" -DCMAKE_BUILD_TYPE=Release -DCMAKE_TOOLCHAIN_FILE=C:\vcpkg\scripts\buildsystems\vcpkg.cmake
cmake --build build
```

O resultado é `SkyrimPlugin\build\ThuUmShout.dll`.

Observações:
- O plugin usa o triplet `x64-windows-static-md`, definido no `CMakeLists.txt`. Assim `spdlog` e `fmt` ficam estáticos e a DLL não depende de DLLs extras.
- Se o caminho do projeto tiver espaços, o NMake pode falhar. Nesse caso, use um drive virtual com `subst` apontando para a pasta `SkyrimPlugin`.

---

## Instalação no jogo

1. Instale o SKSE64 e a Address Library (versão 1.7.104).
2. Copie `ThuUmShout.dll` para `Skyrim Special Edition\Data\SKSE\Plugins\`.
3. Abra o Skyrim pelo SKSE64, carregue um save e deixe a janela focada.

Para uma instalação mais simples, use o pacote em `pacote/`, com instruções em `pacote/instalacao/instalacao.html`.

---

## Dicionário de shouts

O arquivo `Dicionario/Shouts.json` guarda, para cada shout:

```json
{"shout": "Fus Ro Dah", "palavras": ["Fus", "Ro", "Dah"], "FormId": "00013E07"}
```

- `shout`: o nome que o app usa.
- `palavras`: as palavras de poder, como o programa deve reconhecê-las.
- `FormId`: o id do shout no jogo. É o caminho preferido: o app envia esse id e o plugin localiza o shout exato, sem depender de nome ou de palavras.

Os ids dos shouts vanilla começam com `00` (são do Skyrim.esm), então não mudam conforme a ordem de carga dos mods.

Para listar os ids do seu jogo, use o comando `LISTAR` do plugin. Ele grava no log `ThuUmShout.log` uma linha por shout, com id, nome e palavras.

---

## Protocolo entre o app e o plugin

O app envia uma mensagem UDP por shout, em UTF-8:

| Mensagem | Efeito |
|---|---|
| `NIVEL<n>:ID:<formId>` | Equipa o shout e segura o Z pelo tempo do nível `n` (ex.: `NIVEL2:ID:00013E07`). |
| `NIVEL<n>:<nome>` | Mesmo efeito, buscando o shout pelo nome ou pelas palavras. |
| `EQUIPAR:<nome>` | Só equipa o shout (diagnóstico). |
| `LISTAR` | Grava no log a lista de shouts do jogo (diagnóstico). |

Tempos de segurar o Z por nível: nível 1 = 150 ms, nível 2 = 400 ms, nível 3 = 1000 ms.

O plugin só executa as ações quando a janela do jogo está em primeiro plano, porque o envio da tecla Z depende do foco.

---

## Aprendizagem

Cada pessoa fala as palavras de um jeito diferente. A aprendizagem permite ensinar ao programa a sua forma de falar. Depois de ensinado, a grafia passa a ser reconhecida.

### Ligar ou desligar

Na janela principal, grupo **Aprendizagem**, marque ou desmarque **Ligar Aprendizagem**.

- **Ligada:** se nenhum shout for reconhecido, abre a janela "Reconhecimento" perguntando se você quer ensinar a grafia ouvida.
- **Desligada:** o resultado aparece só na barra de status.

### Quando a janela aparece

A janela "Reconhecimento" aparece **só quando nenhum shout parecido foi encontrado**. No caso de empate, o programa não executa nada e também não abre a janela.

### Como ensinar

1. Clique em **Ensinar** na janela "Reconhecimento".
2. Em **Shout**, escolha o shout que você queria falar.
3. Em **Palavras que queria dizer**, marque as palavras que você tentou falar.
4. Em **Grafia ouvida**, confira o texto que o programa ouviu. Para mais de uma grafia, separe por vírgula.
5. Clique em **Salvar**.

Há dois casos:
- **Uma palavra marcada:** a grafia vira uma forma alternativa daquela palavra. Exemplo: marcar "Wuld" e informar "wood".
- **Duas ou mais palavras marcadas:** a grafia vira sinônimo da sequência inteira. Exemplo: marcar "Wuld" e "Nah" e informar "woodnah".

Se a grafia já for usada por outra palavra, o programa pede confirmação ("Possível conflito").

O efeito é imediato: o programa recria o `Fonetica.json` ao salvar, sem precisar reiniciar.

### Ver e remover aprendizados

Clique em **Aprendizados...** na janela principal. A lista mostra cada item no formato:

```
palavra: Wuld  ←  wood
sequência: Wuld Nah (Wuld Nah Kest)  ←  woodnah
```

Para remover um item errado, selecione-o e apague. Ao fechar a janela, o reconhecimento é atualizado.

### Onde ficam os dados

Os aprendizados ficam na pasta `Aprendizados`, ao lado do executável. O programa grava estes arquivos:

- `VariantesAprendidas.json`: grafias de palavras individuais.
- `SinonimosAprendidos.json`: grafias de sequências de palavras.
- `Fonetica.json`: índice gerado a partir do cadastro e dos aprendizados.

Para começar do zero, feche o programa e apague a pasta `Aprendizados` do executável que você usa. Ao abrir de novo, ele usa só as grafias de fábrica.

Como a pasta `Aprendizados` está versionada neste repositório, a sua forma de falar fica visível para quem tiver acesso ao repositório.

### Dicas

- Ensine só o que o programa realmente ouviu errado. Não ensine grafias genéricas, como "a" ou "o".
- Se algo der errado, remova o item em **Aprendizados...**.

Manual completo: `pacote/instalacao/manual_aprendizagem.txt`.

---

## Solução de problemas

| Sintoma | O que verificar |
|---|---|
| Nada acontece no jogo | O Skyrim está aberto pelo SKSE64, com a janela focada? |
| O plugin não carrega | SKSE64 e Address Library são da versão 1.7.104? |
| O shout não é reconhecido | Ative a aprendizagem e ensine a grafia. Veja a barra de status para o que foi ouvido. |
| O app não reconhece nada | Os modelos estão em `modelos\`? |
| Microfone não aparece | Troque a API para **WaveInEvent (MME)**. |
| Erro de compilação do plugin com caminho | Use `subst` para um caminho sem espaços. |
| `vcpkg.cmake` não encontrado | Confira o caminho do vcpkg no `-DCMAKE_TOOLCHAIN_FILE`. |

Logs:
- **Plugin:** `Documentos\My Games\Skyrim Special Edition\SKSE\ThuUmShout.log`.

---

## Limitações conhecidas

- Os shouts são em inglês. O reconhecimento não funciona com outros idiomas.
- O plugin foi testado só na versão 1.7.104 (Anniversary Edition).
- Alguns shouts do jogo têm palavras de placeholder (`DragonFire01`) e não podem ser reconhecidos pelas palavras. Use o `FormId` para esses casos.
- Os comandos `LISTAR` e `EQUIPAR:` são de diagnóstico. Podem ser removidos em uma versão final.

---

## Créditos

- Autor: a definir.
- Bibliotecas: NAudio, Whisper.net, sherpa-onnx, CommonLibSSE-NG, SKSE64, vcpkg.
- Referência do método de segurar a tecla do grito: Dragonborn Speaks Naturally.

## Licença

A definir.
