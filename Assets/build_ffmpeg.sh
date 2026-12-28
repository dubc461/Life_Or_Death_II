#!/bin/sh
# Build the Windows x64 media tool from a clean FFmpeg 9.1 source tree.
# Run with MSYS2 sh, GNU make and LLVM-MinGW on PATH.
set -eu
src=${1:?Usage: sh build_ffmpeg.sh /path/to/ffmpeg-9.1}
tools=$(cd "$(dirname "$0")" && pwd)/tools
cd "$src"
sh ./configure \
  --target-os=mingw32 --arch=x86_64 --enable-cross-compile \
  --cross-prefix=x86_64-w64-mingw32- --cc=x86_64-w64-mingw32-clang \
  --cxx=x86_64-w64-mingw32-clang++ --disable-x86asm --disable-autodetect \
  --disable-debug --disable-doc --disable-network --disable-avdevice \
  --disable-programs --enable-ffmpeg --disable-everything --enable-small \
  --enable-protocol=file,pipe --enable-demuxer=avi,flac,wav \
  --enable-muxer=avi,flac,wav,null \
  --enable-decoder=indeo5,cinepak,flac,pcm_s16le,pcm_u8 \
  --enable-encoder=cinepak,flac,pcm_s16le,wrapped_avframe \
  --enable-filter=scale,aresample --extra-cflags="-ffunction-sections -fdata-sections" \
  --extra-ldflags=-Wl,--gc-sections
make -j"${JOBS:-4}" ffmpeg.exe
mkdir -p "$tools"
cp ffmpeg.exe "$tools/ffmpeg.exe"
cp COPYING.LGPLv2.1 "$tools/ffmpeg.LICENSE.txt"
