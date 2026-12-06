#pragma once

// Cabeçalhos pré-compilados: incluídos antes de qualquer arquivo do plugin.
// Os cabeçalhos do CommonLibSSE-NG vêm primeiro: a biblioteca rejeita cabeçalhos do Windows incluídos antes dela.

#include <cstddef>
#include <cstdint>
#include <memory>
#include <string>
#include <string_view>

#include "RE/Skyrim.h"
#include "SKSE/SKSE.h"

// Winsock2 depois do CommonLib (o uso do UDP fica em main.cpp).
#include <winsock2.h>
#include <ws2tcpip.h>

// Permite os literais "texto"sv usados no arquivo gerado pelo CommonLibSSE.
using namespace std::literals;
