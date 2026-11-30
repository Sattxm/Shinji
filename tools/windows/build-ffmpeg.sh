#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-2.0-or-later
#
# Builds the ffmpeg.exe and ffprobe.exe that Shinji bundles, from pinned sources, as static Windows x64 executables
# (no DLLs besides Windows' own), with everything the Shinji Quality Engine uses:
#   encoders  x264 (8/10-bit), x265, SVT-AV1, NVENC (nv-codec-headers), AMF, Quick Sync (libvpl), Media Foundation, AAC
#   decoders  everything FFmpeg has, dav1d for AV1, Opus
#   filters   zscale (zimg: HDR tone mapping), libvmaf (VMAF scores), and FFmpeg's own (tonemap, cas, tmix, mpdecimate...)
#
# Runs on Linux with mingw-w64 (posix threads), nasm, meson, ninja, cmake, autotools, pkg-config and xxd.
# Usage: tools/windows/build-ffmpeg.sh <work-dir> <out-dir>
# Writes <out-dir>/ffmpeg.exe, ffprobe.exe, BUILD-MANIFEST.txt (every source URL, tag and commit) and the licences.
# The same script is the "corresponding source" recipe the GPL asks for (THIRD-PARTY-NOTICES.md).
set -euo pipefail

WORK=${1:?work dir}
OUT=${2:?out dir}
HOST=x86_64-w64-mingw32
JOBS=${JOBS:-$(nproc)}
SRC=$WORK/src
PREFIX=$WORK/prefix
mkdir -p "$SRC" "$PREFIX" "$OUT"
WORK=$(cd "$WORK" && pwd); SRC=$WORK/src; PREFIX=$WORK/prefix; OUT=$(cd "$OUT" && pwd)
MANIFEST=$OUT/BUILD-MANIFEST.txt
: > "$MANIFEST"

# name | git url | tag or commit
SOURCES=(
  "zlib|https://github.com/madler/zlib.git|v1.3.2"
  "x264|https://github.com/mirror/x264.git|31e19f92f00c7003fa115047ce50978bc98c3a0d"
  "x265|https://bitbucket.org/multicoreware/x265_git.git|4.2"
  "svt-av1|https://github.com/AOMediaCodec/SVT-AV1.git|v4.3.1"
  "dav1d|https://github.com/videolan/dav1d.git|1.5.5"
  "zimg|https://github.com/sekrit-twc/zimg.git|release-3.0.6"
  "vmaf|https://github.com/Netflix/vmaf.git|v3.2.1"
  "opus|https://github.com/xiph/opus.git|v1.6.1"
  "nv-codec-headers|https://github.com/FFmpeg/nv-codec-headers.git|n12.1.14.0"
  "amf|https://github.com/GPUOpen-LibrariesAndSDKs/AMF.git|v1.5.3"
  "libvpl|https://github.com/intel/libvpl.git|v2.17.0"
  "ffmpeg|https://github.com/FFmpeg/FFmpeg.git|n9.1"
)

fetch() {
  local name=$1 url=$2 ref=$3 dir=$SRC/$1
  if [ ! -d "$dir/.git" ]; then
    if [[ $ref =~ ^[0-9a-f]{40}$ ]]; then
      git init -q "$dir" && git -C "$dir" remote add origin "$url"
      git -C "$dir" fetch -q --depth 1 origin "$ref" && git -C "$dir" checkout -q FETCH_HEAD
    elif [ "$name" = amf ]; then
      # only the public headers are needed (the repository is large)
      git clone -q --depth 1 --branch "$ref" --filter=blob:none --sparse "$url" "$dir"
      git -C "$dir" sparse-checkout set amf/public/include
    else
      git -c advice.detachedHead=false clone -q --depth 1 --branch "$ref" "$url" "$dir"
    fi
  fi
  echo "$name $url $ref $(git -C "$dir" rev-parse HEAD)" >> "$MANIFEST"
}

for s in "${SOURCES[@]}"; do IFS='|' read -r n u r <<< "$s"; fetch "$n" "$u" "$r"; done

export PKG_CONFIG_LIBDIR=$PREFIX/lib/pkgconfig
export PKG_CONFIG_PATH=
export CFLAGS="-O2 -pipe" CXXFLAGS="-O2 -pipe" LDFLAGS="-static -static-libgcc -static-libstdc++"

cat > "$WORK/cross.meson" <<EOF
[binaries]
c = '$HOST-gcc'
cpp = '$HOST-g++'
ar = '$HOST-ar'
strip = '$HOST-strip'
windres = '$HOST-windres'
pkg-config = 'pkg-config'
nasm = 'nasm'
[host_machine]
system = 'windows'
cpu_family = 'x86_64'
cpu = 'x86_64'
endian = 'little'
EOF
cat > "$WORK/toolchain.cmake" <<EOF
set(CMAKE_SYSTEM_NAME Windows)
set(CMAKE_SYSTEM_PROCESSOR x86_64)
set(CMAKE_C_COMPILER $HOST-gcc)
set(CMAKE_CXX_COMPILER $HOST-g++)
set(CMAKE_RC_COMPILER $HOST-windres)
set(CMAKE_ASM_NASM_COMPILER nasm)
set(CMAKE_FIND_ROOT_PATH $PREFIX /usr/$HOST)
set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)
set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)
EOF
CMAKE=(cmake -G Ninja -DCMAKE_TOOLCHAIN_FILE="$WORK/toolchain.cmake" -DCMAKE_BUILD_TYPE=Release -DCMAKE_INSTALL_PREFIX="$PREFIX" -DBUILD_SHARED_LIBS=OFF)
step() { echo "== $(date +%T) $*"; }

step zlib
( cd "$SRC/zlib" && make -s -f win32/Makefile.gcc PREFIX=$HOST- clean >/dev/null 2>&1 || true
  make -s -f win32/Makefile.gcc PREFIX=$HOST- -j"$JOBS" libz.a
  make -s -f win32/Makefile.gcc PREFIX=$HOST- BINARY_PATH="$PREFIX/bin" INCLUDE_PATH="$PREFIX/include" LIBRARY_PATH="$PREFIX/lib" install )

step x264
( cd "$SRC/x264" && ./configure --host=$HOST --cross-prefix=$HOST- --prefix="$PREFIX" --enable-static --disable-cli --bit-depth=all \
    --disable-opencl --disable-lavf --disable-swscale >/dev/null && make -s -j"$JOBS" && make -s install-lib-static )

step x265
( mkdir -p "$SRC/x265/build-win" && cd "$SRC/x265/build-win" && "${CMAKE[@]}" ../source -DENABLE_SHARED=OFF -DENABLE_CLI=OFF \
    -DENABLE_ASSEMBLY=ON >/dev/null && ninja -j"$JOBS" >/dev/null && ninja install >/dev/null )
# A static link has no libgcc_s; x265.pc names it on some toolchains.
sed -i 's/-lgcc_s//g; s/-lgcc //g' "$PREFIX/lib/pkgconfig/x265.pc"

step svt-av1
( mkdir -p "$SRC/svt-av1/build-win" && cd "$SRC/svt-av1/build-win" && "${CMAKE[@]}" .. -DBUILD_APPS=OFF -DBUILD_DEC=OFF \
    -DBUILD_TESTING=OFF -DENABLE_AVX512=OFF >/dev/null && ninja -j"$JOBS" >/dev/null && ninja install >/dev/null )

step dav1d
( cd "$SRC/dav1d" && rm -rf build-win && meson setup build-win --cross-file "$WORK/cross.meson" --prefix="$PREFIX" --libdir=lib \
    --buildtype=release -Ddefault_library=static -Denable_tools=false -Denable_tests=false >/dev/null && ninja -C build-win -j"$JOBS" install >/dev/null )

step zimg
( cd "$SRC/zimg" && ./autogen.sh >/dev/null 2>&1 && ./configure --host=$HOST --prefix="$PREFIX" --enable-static --disable-shared >/dev/null \
    && make -s -j"$JOBS" && make -s install )

step vmaf
( cd "$SRC/vmaf/libvmaf" && rm -rf build-win && meson setup build-win --cross-file "$WORK/cross.meson" --prefix="$PREFIX" --libdir=lib \
    --buildtype=release -Ddefault_library=static -Denable_tests=false -Denable_docs=false -Dbuilt_in_models=true -Denable_float=true >/dev/null \
    && ninja -C build-win -j"$JOBS" install >/dev/null )
# libvmaf is C++ inside: a static link needs the C++ runtime after it.
sed -i 's/^Libs.private:.*/& -lstdc++/' "$PREFIX/lib/pkgconfig/libvmaf.pc" || true
grep -q '^Libs.private' "$PREFIX/lib/pkgconfig/libvmaf.pc" || echo 'Libs.private: -lstdc++' >> "$PREFIX/lib/pkgconfig/libvmaf.pc"

step opus
( mkdir -p "$SRC/opus/build-win" && cd "$SRC/opus/build-win" && "${CMAKE[@]}" .. -DOPUS_BUILD_PROGRAMS=OFF -DOPUS_BUILD_TESTING=OFF \
    -DOPUS_FORTIFY_SOURCE=OFF >/dev/null && ninja -j"$JOBS" >/dev/null && ninja install >/dev/null )

step nv-codec-headers
( cd "$SRC/nv-codec-headers" && make -s PREFIX="$PREFIX" install )

step amf
( mkdir -p "$PREFIX/include/AMF" && cp -r "$SRC/amf/amf/public/include/." "$PREFIX/include/AMF/" )

step libvpl
( mkdir -p "$SRC/libvpl/build-win" && cd "$SRC/libvpl/build-win" && "${CMAKE[@]}" .. -DBUILD_TOOLS=OFF -DBUILD_EXAMPLES=OFF \
    -DINSTALL_EXAMPLES=OFF -DBUILD_TESTS=OFF -DINSTALL_DEV=ON >/dev/null && ninja -j"$JOBS" >/dev/null && ninja install >/dev/null )

step ffmpeg
( cd "$SRC/ffmpeg" && ./configure --prefix="$PREFIX" --arch=x86_64 --target-os=mingw32 --cross-prefix=$HOST- --enable-cross-compile \
    --pkg-config=pkg-config --pkg-config-flags=--static --extra-cflags="-I$PREFIX/include" --extra-ldflags="-L$PREFIX/lib -static" \
    --extra-libs="-lstdc++ -lwinpthread" \
    --enable-gpl --enable-version3 --disable-debug --disable-doc --disable-ffplay --enable-static --disable-shared --disable-w32threads \
    --enable-pthreads \
    --enable-zlib --enable-libx264 --enable-libx265 --enable-libsvtav1 --enable-libdav1d --enable-libzimg --enable-libvmaf --enable-libopus \
    --enable-ffnvcodec --enable-nvenc --enable-nvdec --enable-amf --enable-libvpl --enable-d3d11va --enable-dxva2 --enable-mediafoundation \
    > "$WORK/ffmpeg-configure.log" 2>&1 || { tail -40 "$WORK/ffmpeg-configure.log"; tail -60 ffbuild/config.log; exit 1; }
  make -s -j"$JOBS" ffmpeg.exe ffprobe.exe )

step package
cp "$SRC/ffmpeg/ffmpeg.exe" "$SRC/ffmpeg/ffprobe.exe" "$OUT/"
$HOST-strip "$OUT/ffmpeg.exe" "$OUT/ffprobe.exe"
mkdir -p "$OUT/licenses"
cp "$SRC/ffmpeg/COPYING.GPLv3" "$OUT/licenses/FFmpeg-COPYING.GPLv3"; cp "$SRC/ffmpeg/LICENSE.md" "$OUT/licenses/FFmpeg-LICENSE.md"
cp "$SRC/x264/COPYING" "$OUT/licenses/x264-COPYING"; cp "$SRC/x265/COPYING" "$OUT/licenses/x265-COPYING"
cp "$SRC/svt-av1/LICENSE.md" "$OUT/licenses/SVT-AV1-LICENSE.md"; cp "$SRC/svt-av1/PATENTS.md" "$OUT/licenses/SVT-AV1-PATENTS.md"
cp "$SRC/dav1d/COPYING" "$OUT/licenses/dav1d-COPYING"; cp "$SRC/zimg/COPYING" "$OUT/licenses/zimg-COPYING"
cp "$SRC/vmaf/LICENSE" "$OUT/licenses/libvmaf-LICENSE"; cp "$SRC/opus/COPYING" "$OUT/licenses/opus-COPYING"
cp "$SRC/zlib/LICENSE" "$OUT/licenses/zlib-LICENSE"; cp "$SRC/libvpl/LICENSE" "$OUT/licenses/libvpl-LICENSE"
echo "configure: $(grep -m1 'FFMPEG_CONFIGURATION' "$SRC/ffmpeg/config.h" | cut -c1-2000)" >> "$MANIFEST"
( cd "$OUT" && sha256sum ffmpeg.exe ffprobe.exe >> "$MANIFEST" )
step "done: $OUT"
