cmake_minimum_required(VERSION 3.21)

# Liga spdlog/fmt estaticamente: sem isso o plugin depende de spdlog.dll e fmt.dll,
# que não existem na pasta do Skyrim (erro 0x7E do SKSE).
set(VCPKG_TARGET_TRIPLET "x64-windows-static-md" CACHE STRING "")

project(ThuUmShout LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# CommonLibSSE-NG: biblioteca com os tipos e funções do Skyrim (SE/AE).
set(BUILD_TESTS OFF CACHE BOOL "" FORCE)
# O plugin é só para SE/AE: VR desligado (evita a dependência de openvr).
set(ENABLE_SKYRIM_VR OFF CACHE BOOL "" FORCE)
add_subdirectory(extern/CommonLibSSE-NG)
include("${CMAKE_CURRENT_SOURCE_DIR}/extern/CommonLibSSE-NG/cmake/CommonLibSSE.cmake")

add_commonlibsse_plugin(${PROJECT_NAME}
    SOURCES src/main.cpp
    NAME "ThuUmShout"
    AUTHOR "Thu'um Voice Controller"
    VERSION 1.0.0)

target_link_libraries(${PROJECT_NAME} PRIVATE CommonLibSSE::CommonLibSSE ws2_32)

# windows.h sem winsock.h antigo: evita conflito com winsock2.h (usado para o UDP).
target_compile_definitions(${PROJECT_NAME} PRIVATE WIN32_LEAN_AND_MEAN NOMINMAX)

# Cabeçalho pré-compilado: garante a biblioteca padrão antes de qualquer arquivo do plugin.
target_precompile_headers(${PROJECT_NAME} PRIVATE src/pch.h)
