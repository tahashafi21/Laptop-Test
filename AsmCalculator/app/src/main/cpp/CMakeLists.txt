cmake_minimum_required(VERSION 3.22.1)
project(asmcalc C ASM)
add_library(asmcalc SHARED jni_bridge.c calc_arm64.S)
