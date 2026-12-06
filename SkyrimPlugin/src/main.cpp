#include "pch.h"

#include <spdlog/sinks/basic_file_sink.h>

#include <winsock2.h>
#include <ws2tcpip.h>

#include <algorithm>
#include <cctype>
#include <chrono>
#include <cstdlib>
#include <filesystem>
#include <format>
#include <string>
#include <string_view>
#include <thread>

namespace {

// Porta UDP local em que o programa de reconhecimento envia o nome do shout.
constexpr std::uint16_t kPorta = 52331;

SOCKET g_socket = INVALID_SOCKET;

/// Compara nomes sem diferenciar maiúsculas e minúsculas.
bool MesmoNome(const char* nomeDoJogo, std::string_view nomeRecebido) {
    if (!nomeDoJogo) {
        return false;
    }

    std::string_view jogo{nomeDoJogo};
    return jogo.size() == nomeRecebido.size() &&
           std::equal(jogo.begin(), jogo.end(), nomeRecebido.begin(), [](char a, char b) {
               return std::tolower(static_cast<unsigned char>(a)) == std::tolower(static_cast<unsigned char>(b));
           });
}

/// Monta as palavras de poder do shout separadas por espaço (ex.: "Fus Ro Dah"). Vazio se alguma palavra falta.
std::string PalavrasDoShout(RE::TESShout* shout) {
    std::string palavras;
    for (const auto& variacao : shout->variations) {
        if (!variacao.word || !variacao.word->GetFullName()) {
            return {};
        }
        if (!palavras.empty()) {
            palavras += ' ';
        }
        palavras += variacao.word->GetFullName();
    }
    return palavras;
}

/// Compara as palavras de poder do shout com o texto recebido, sem diferenciar maiúsculas.
bool MesmoPalavras(RE::TESShout* shout, std::string_view nomeRecebido) {
    const std::string palavras = PalavrasDoShout(shout);
    return !palavras.empty() && MesmoNome(palavras.c_str(), nomeRecebido);
}

/// Tempo (ms) de segurar a tecla do grito para cada nível (índice = nível). Estimativas: ajustar pelo log.
constexpr int kSegurarMs[] = {0, 150, 400, 1000};

/// Segura a tecla Z pelo tempo do nível. O jogo trata o grito (voz, animação, efeito e cooldown)
/// como faria com a tecla real. Usa o scancode do Z (44), como o Dragonborn Speaks Naturally.
/// Roda numa thread própria, fora da thread do jogo.
void PressionarZ(int milissegundos) {
    constexpr WORD kScanCodeZ = 0x2C;

    INPUT pressionar{};
    pressionar.type = INPUT_KEYBOARD;
    pressionar.ki.wScan = kScanCodeZ;
    pressionar.ki.dwFlags = KEYEVENTF_SCANCODE;

    INPUT soltar = pressionar;
    soltar.ki.dwFlags = KEYEVENTF_SCANCODE | KEYEVENTF_KEYUP;

    SendInput(1, &pressionar, sizeof(INPUT));
    std::this_thread::sleep_for(std::chrono::milliseconds(milissegundos));
    SendInput(1, &soltar, sizeof(INPUT));
}

/// Equipa o shout e, se não for só equipar, segura o Z pelo tempo do nível. Roda na thread principal do jogo.
void ExecutarShoutEncontrado(RE::TESShout* shout, const std::string& nome, bool apenasEquipar, int nivel) {
    auto* jogador = RE::PlayerCharacter::GetSingleton();
    if (!jogador || !shout) {
        return;
    }

    if (!jogador->HasShout(shout)) {
        SKSE::log::info("Shout ainda nao aprendido pelo personagem: {}", nome);
        return;
    }

    // Equipa o shout e registra qual está equipado de fato.
    RE::ActorEquipManager::GetSingleton()->EquipShout(jogador, shout);
    const RE::TESShout* atual = jogador->GetCurrentShout();
    SKSE::log::info("Shout equipado: {}", atual && atual->GetFullName() ? atual->GetFullName() : "<nenhum>");
    if (apenasEquipar) {
        return;
    }

    // Nível = tempo de segurar o Z (1 = toque, 2 = médio, 3 = longo).
    const int ms = kSegurarMs[nivel];
    SKSE::log::info("Shout pelo Z: {} (nivel {}, {} ms)", nome, nivel, ms);
    std::thread(PressionarZ, ms).detach();
}

/// Executa o shout pelo nome ou pelas palavras. Roda na thread principal do jogo (via SKSE task).
void ExecutarShout(const std::string& nome, bool apenasEquipar, int nivel) {
    auto& shouts = RE::TESDataHandler::GetSingleton()->GetFormArray<RE::TESShout>();
    for (RE::TESShout* shout : shouts) {
        if (!shout || !(MesmoNome(shout->GetFullName(), nome) || MesmoPalavras(shout, nome))) {
            continue;
        }

        ExecutarShoutEncontrado(shout, nome, apenasEquipar, nivel);
        return;
    }

    SKSE::log::warn("Shout nao encontrado no jogo: {}", nome);

    // Diagnóstico: lista os shouts do jogo com nome e palavras, para comparar com o texto recebido.
    for (RE::TESShout* shout : shouts) {
        if (!shout) {
            continue;
        }
        const std::string palavras = PalavrasDoShout(shout);
        SKSE::log::info("Shout no jogo: nome='{}' palavras='{}'", shout->GetFullName() ? shout->GetFullName() : "",
                        palavras.empty() ? "<sem palavras>" : palavras);
    }
}

/// Executa o shout pelo id do formulário (ex.: 00013E07), sem depender do nome. Roda na thread do jogo.
void ExecutarShoutPorId(std::uint32_t id, bool apenasEquipar, int nivel) {
    RE::TESShout* shout = RE::TESForm::LookupByID<RE::TESShout>(id);
    if (!shout) {
        SKSE::log::warn("Shout com id {:08X} nao encontrado no jogo.", id);
        return;
    }
    const char* nome = shout->GetFullName();
    ExecutarShoutEncontrado(shout, nome ? nome : "", apenasEquipar, nivel);
}

/// Grava no log todos os shouts do jogo, com ID, nome e palavras. Disparado pelo comando LISTAR.
void ListarShouts() {
    auto& shouts = RE::TESDataHandler::GetSingleton()->GetFormArray<RE::TESShout>();
    for (RE::TESShout* shout : shouts) {
        if (!shout) {
            continue;
        }
        const char* nome = shout->GetFullName();
        const std::string palavras = PalavrasDoShout(shout);
        SKSE::log::info("LISTA id={:08X} nome='{}' palavras='{}'", shout->GetFormID(), nome ? nome : "",
                        palavras.empty() ? "<sem palavras>" : palavras);
    }
    SKSE::log::info("Fim da listagem de shouts.");
}

/// Thread que recebe os nomes dos shouts e agenda a execução na thread principal do jogo.
void LerMensagens() {
    char buffer[256];
    while (true) {
        int recebidos = recv(g_socket, buffer, static_cast<int>(sizeof(buffer)) - 1, 0);
        if (recebidos <= 0) {
            break;
        }

        buffer[recebidos] = '\0';
        std::string nome(buffer);

        // "LISTAR" grava no log todos os shouts do jogo (ID, nome e palavras).
        if (nome == "LISTAR") {
            SKSE::GetTaskInterface()->AddTask([]() { ListarShouts(); });
            continue;
        }

        // "EQUIPAR:<shout>" só equipa o shout (diagnóstico).
        // "NIVEL<n>:<shout>" executa o shout no nível n (1 a 3). Sem prefixo, usa o nível 3.
        const bool apenasEquipar = nome.rfind("EQUIPAR:", 0) == 0;
        if (apenasEquipar) {
            nome.erase(0, 8);
        }
        int nivel = 3;
        if (nome.size() > 7 && nome.rfind("NIVEL", 0) == 0 && nome[5] >= '1' && nome[5] <= '3' && nome[6] == ':') {
            nivel = nome[5] - '0';
            nome.erase(0, 7);
        }

        // "ID:<formId>" (ex.: ID:00013E07) executa pelo id do shout, que é o caminho preferido.
        if (nome.rfind("ID:", 0) == 0) {
            const auto id = static_cast<std::uint32_t>(std::strtoul(nome.c_str() + 3, nullptr, 16));
            SKSE::GetTaskInterface()->AddTask([id, apenasEquipar, nivel]() { ExecutarShoutPorId(id, apenasEquipar, nivel); });
            continue;
        }

        SKSE::GetTaskInterface()->AddTask([nome, apenasEquipar, nivel]() { ExecutarShout(nome, apenasEquipar, nivel); });
    }
}

void IniciarServidor() {
    WSADATA dadosWsa{};
    if (WSAStartup(MAKEWORD(2, 2), &dadosWsa) != 0) {
        SKSE::log::error("Falha ao iniciar o Winsock.");
        return;
    }

    g_socket = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    if (g_socket == INVALID_SOCKET) {
        SKSE::log::error("Falha ao criar o socket UDP.");
        return;
    }

    sockaddr_in endereco{};
    endereco.sin_family = AF_INET;
    endereco.sin_port = htons(kPorta);
    inet_pton(AF_INET, "127.0.0.1", &endereco.sin_addr);

    if (bind(g_socket, reinterpret_cast<sockaddr*>(&endereco), sizeof(endereco)) != 0) {
        SKSE::log::error("Porta UDP {} ocupada. O shout nao sera executado.", kPorta);
        return;
    }

    SKSE::log::info("Ouvindo shouts na porta UDP {}.", kPorta);
    std::thread(LerMensagens).detach();
}

void ConfigurarLog() {
    auto pasta = SKSE::log::log_directory();
    if (!pasta) {
        return;
    }

    auto arquivo = *pasta / "ThuUmShout.log";
    auto logger = std::make_shared<spdlog::logger>(
        "ThuUmShout", std::make_shared<spdlog::sinks::basic_file_sink_mt>(arquivo.string(), true));
    spdlog::set_default_logger(std::move(logger));
    spdlog::set_level(spdlog::level::info);
    spdlog::flush_on(spdlog::level::info);
}

}  // namespace

SKSEPluginLoad(const SKSE::LoadInterface* skse) {
    // A biblioteca de endereços (versionlib) é aberta por caminho relativo ("Data/SKSE/Plugins/...").
    // Garante que o diretório atual seja a pasta do executável do jogo antes de qualquer coisa.
    wchar_t caminhoExe[MAX_PATH]{};
    if (GetModuleFileNameW(nullptr, caminhoExe, MAX_PATH) > 0) {
        std::error_code erro;
        std::filesystem::current_path(std::filesystem::path(caminhoExe).parent_path(), erro);
    }

    // O log vem antes do SKSE::Init, que já abre a biblioteca de endereços e pode falhar.
    ConfigurarLog();
    SKSE::log::info("Executavel: {}", std::filesystem::path(caminhoExe).string());
    SKSE::log::info("Diretorio atual: {}", std::filesystem::current_path().string());

    SKSE::Init(skse);

    // O servidor só inicia depois que os dados do jogo (formulários, shouts) estiverem carregados.
    SKSE::GetMessagingInterface()->RegisterListener([](SKSE::MessagingInterface::Message* mensagem) {
        if (mensagem->type == SKSE::MessagingInterface::kDataLoaded) {
            IniciarServidor();
        }
    });

    return true;
}
