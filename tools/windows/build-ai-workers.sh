#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-2.0-or-later
#
# Builds the AI workers Shinji bundles as static Windows x64 executables, from pinned sources:
#   rife-ncnn-vulkan.exe        (MIT, nihui/rife-ncnn-vulkan)        frame interpolation
#   realesrgan-ncnn-vulkan.exe  (MIT, xinntao/Real-ESRGAN-ncnn-vulkan) upscaling
# Both use ncnn (BSD-3-Clause) on Vulkan; at run time they need only Windows and the graphics driver's vulkan-1.dll.
#
# Usage: tools/windows/build-ai-workers.sh <work-dir> <out-dir> [realesrgan-models-dir]
# Writes <out-dir>/rife/{rife-ncnn-vulkan.exe,models/rife-v4.6}, <out-dir>/realesrgan/{realesrgan-ncnn-vulkan.exe,models/*},
# their licences and BUILD-MANIFEST.txt (sources, commits, SHA-256 of every file).
set -euo pipefail

WORK=${1:?work dir}; OUT=${2:?out dir}; ESRGAN_MODELS=${3:-}
HOST=x86_64-w64-mingw32
JOBS=${JOBS:-$(nproc)}
mkdir -p "$WORK" "$OUT"; WORK=$(cd "$WORK" && pwd); OUT=$(cd "$OUT" && pwd)
MANIFEST=$OUT/BUILD-MANIFEST.txt
: > "$MANIFEST"

clone() { # dir url commit
  if [ ! -d "$1/.git" ]; then
    git init -q "$1" && git -C "$1" remote add origin "$2"
    git -C "$1" fetch -q --depth 1 origin "$3" && git -C "$1" checkout -q FETCH_HEAD
    # Some submodules are listed with SSH addresses (git@github.com:...), which need a key: fetch them over HTTPS.
    git -c url."https://github.com/".insteadOf="git@github.com:" -C "$1" submodule update -q --init --recursive --depth 1
  fi
  echo "$(basename "$1") $2 $(git -C "$1" rev-parse HEAD)" >> "$MANIFEST"
  git -C "$1" submodule status --recursive | sed 's/^/  submodule /' >> "$MANIFEST"
}
clone "$WORK/rife" https://github.com/nihui/rife-ncnn-vulkan.git a7532fc3f9f8f008cd6eecd6f2ffe2a9698e0cf7
clone "$WORK/realesrgan" https://github.com/xinntao/Real-ESRGAN-ncnn-vulkan.git 37026f49824c5cf84062e7c6a5dd71445dcf610f

# An import library for vulkan-1.dll with the core functions only (Vulkan 1.0-1.3, which every vulkan-1.dll exports);
# extension functions are fetched at run time by ncnn itself.
python3 - "$WORK/vulkan-1.def" <<'EOF'
import re, sys
block, names = None, []
for line in open('/usr/include/vulkan/vulkan_core.h'):
    m = re.match(r'#define (VK_[A-Z0-9_]+) 1\s*$', line)
    if m: block = m.group(1)
    f = re.search(r'VKAPI_ATTR \w+ VKAPI_CALL (vk\w+)\(', line)
    if f and block and block.startswith('VK_VERSION_1_'): names.append(f.group(1))
open(sys.argv[1], 'w').write('LIBRARY vulkan-1.dll\nEXPORTS\n' + '\n'.join(dict.fromkeys(names)) + '\n')
print(len(names), 'core Vulkan functions')
EOF
$HOST-dlltool -d "$WORK/vulkan-1.def" -l "$WORK/libvulkan-1.a" -D vulkan-1.dll
# Only the Vulkan headers on the include path (pointing at /usr/include would let Linux's libc headers shadow MinGW's).
rm -rf "$WORK/vulkan-include" && mkdir -p "$WORK/vulkan-include"
cp -r /usr/include/vulkan "$WORK/vulkan-include/"
[ -d /usr/include/vk_video ] && cp -r /usr/include/vk_video "$WORK/vulkan-include/"

cat > "$WORK/toolchain.cmake" <<EOF
set(CMAKE_SYSTEM_NAME Windows)
set(CMAKE_SYSTEM_PROCESSOR x86_64)
set(CMAKE_C_COMPILER $HOST-gcc)
set(CMAKE_CXX_COMPILER $HOST-g++)
set(CMAKE_RC_COMPILER $HOST-windres)
set(CMAKE_FIND_ROOT_PATH /usr/$HOST)
set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)
set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)
EOF

# The workers' Windows entry point is wmain: -municode goes on their own project only. In the global linker flags it
# would break every CMake feature test (their test programs have main), silently turning off libwebp's SSE2 and OpenMP.
echo 'add_link_options(-municode)' > "$WORK/wmain.cmake"
# (-include cstdint: the pinned glslang inside ncnn expects <cstdint> through other headers, which GCC 13 no longer brings.)
build() { # name source-dir exe cmake-project
  local b="$WORK/$1-build"
  rm -rf "$b" && mkdir -p "$b"
  cmake -S "$2/src" -B "$b" -G Ninja -DCMAKE_TOOLCHAIN_FILE="$WORK/toolchain.cmake" -DCMAKE_BUILD_TYPE=Release \
    -DVulkan_INCLUDE_DIR="$WORK/vulkan-include" -DVulkan_LIBRARY="$WORK/libvulkan-1.a" \
    -DCMAKE_CXX_FLAGS="-include cstdint" \
    -DCMAKE_EXE_LINKER_FLAGS="-static -static-libgcc -static-libstdc++" \
    -DOpenMP_gomp_LIBRARY="$(dirname "$($HOST-gcc -print-libgcc-file-name)")/libgomp.a" \
    "-DCMAKE_PROJECT_$4_INCLUDE=$WORK/wmain.cmake" \
    -DCMAKE_CXX_STANDARD_LIBRARIES="-lole32 -lwindowscodecs -luuid -lshlwapi" > "$b/cmake.log" 2>&1 || { tail -30 "$b/cmake.log"; exit 1; }
  grep -q '^OpenMP_CXX_FLAGS:STRING=-fopenmp' "$b/CMakeCache.txt" || { echo "OpenMP was not detected for $1"; exit 1; }
  ninja -C "$b" -j"$JOBS" "$3" > "$b/build.log" 2>&1 || { grep -m20 -E 'error|undefined' "$b/build.log"; tail -20 "$b/build.log"; exit 1; }
  $HOST-strip "$b/$3"
  # Only Windows' own DLLs and the graphics driver's vulkan-1.dll: anything else would be missing on a user's PC.
  local extra
  extra=$($HOST-objdump -p "$b/$3" | awk '/DLL Name/ {print $3}' | grep -viE '^(kernel32|user32|gdi32|advapi32|shell32|shlwapi|ole32|oleaut32|msvcrt|ws2_32|winmm|vulkan-1)\.dll$' || true)
  if [ -n "$extra" ]; then echo "$3 imports DLLs a user's PC does not have: $extra"; exit 1; fi
}
echo "== $(date +%T) rife"; build rife "$WORK/rife" rife-ncnn-vulkan.exe rife-ncnn-vulkan
echo "== $(date +%T) realesrgan"; build realesrgan "$WORK/realesrgan" realesrgan-ncnn-vulkan.exe realesrgan-ncnn-vulkan

mkdir -p "$OUT/rife/models" "$OUT/realesrgan/models" "$OUT/licenses"
cp "$WORK/rife-build/rife-ncnn-vulkan.exe" "$OUT/rife/"
cp -r "$WORK/rife/models/rife-v4.6" "$OUT/rife/models/"
cp "$WORK/realesrgan-build/realesrgan-ncnn-vulkan.exe" "$OUT/realesrgan/"
if [ -n "$ESRGAN_MODELS" ]; then cp "$ESRGAN_MODELS"/*.param "$ESRGAN_MODELS"/*.bin "$OUT/realesrgan/models/"; fi
cp "$WORK/rife/LICENSE" "$OUT/licenses/rife-ncnn-vulkan-LICENSE"
cp "$WORK/realesrgan/LICENSE" "$OUT/licenses/Real-ESRGAN-ncnn-vulkan-LICENSE"
cp "$WORK/rife/src/ncnn/LICENSE.txt" "$OUT/licenses/ncnn-LICENSE.txt"
( cd "$OUT" && find rife realesrgan -type f | sort | xargs sha256sum ) >> "$MANIFEST"
echo "== $(date +%T) done: $OUT"
