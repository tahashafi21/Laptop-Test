cmake_minimum_required(VERSION 3.22.1)

project(AsmBrowser LANGUAGES ASM)

add_library(asmbrowser SHARED
    native_activity.S
)

find_library(ANDROID_LIB android REQUIRED)

target_compile_options(asmbrowser PRIVATE
    -fPIC
)

target_link_options(asmbrowser PRIVATE
    "-Wl,-z,max-page-size=16384"
)

target_link_libraries(asmbrowser PRIVATE
    ${ANDROID_LIB}
)
