#!/bin/sh
# Build the two Windows media tools from a clean FFmpeg 9.1 source tree.
# Run with MSYS2 sh, Git, GNU make and LLVM-MinGW on PATH.
set -eu
src=${1:?Usage: sh build_ffmpeg.sh /path/to/ffmpeg-9.1}
assets=$(cd "$(dirname "$0")" && pwd)
tools="$assets/tools"
cd "$src"
git apply --no-index "$assets/ffmpeg-cinepak.patch"
trap 'git apply --no-index -R "$assets/ffmpeg-cinepak.patch"' EXIT

build_tool() (
  arch=$1
  prefix="$arch-w64-mingw32-"
  mkdir -p "build-$arch"
  cd "build-$arch"
  sh ../configure \
    --target-os=mingw32 --arch="$arch" --enable-cross-compile \
    --cross-prefix="$prefix" --cc="${prefix}clang" --cxx="${prefix}clang++" \
    --disable-x86asm --disable-autodetect --optflags=-O3 \
    --disable-debug --disable-doc --disable-network --disable-avdevice \
    --disable-programs --enable-ffmpeg --disable-everything \
    --enable-protocol=file,pipe --enable-demuxer=avi,flac,wav \
    --enable-muxer=avi,flac,wav,null \
    --enable-decoder=indeo5,cinepak,flac,pcm_s16le,pcm_u8 \
    --enable-encoder=cinepak,flac,pcm_s16le,wrapped_avframe \
    --enable-filter=scale,aresample --extra-cflags="-ffunction-sections -fdata-sections" \
    --extra-ldflags=-Wl,--gc-sections
  make -j"${JOBS:-4}" ffmpeg.exe
)

build_tool x86_64
build_tool aarch64
mkdir -p "$tools"
cp build-x86_64/ffmpeg.exe "$tools/ffmpeg.exe"
cp build-aarch64/ffmpeg.exe "$tools/ffmpeg-arm64.exe"
cp COPYING.LGPLv2.1 "$tools/ffmpeg.LICENSE.txt"
