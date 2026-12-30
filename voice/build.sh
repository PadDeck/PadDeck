#!/bin/bash
# Builds .build/paddeck-voice on macOS and Linux (build.ps1 does it on Windows). TinyASR (GPL-3.0) is taken at exactly this commit, without its models.
set -euo pipefail
cd "$(dirname "$0")/.."
REV=39021c5372df3d311c9968583c60331e03ab097b; D=.build/tinyasr
mkdir -p .build
# The archive that comes with the app holds the code already and has no .git
if [ -d $D/.git ] || [ ! -f $D/Cargo.toml ]; then if [ "$(git -C $D rev-parse HEAD 2>/dev/null)" != $REV ]; then
  rm -rf $D; git init -q $D; git -C $D remote add origin https://github.com/dkaraush/tinyasr
  git -C $D sparse-checkout set --no-cone /src /include /Cargo.toml /LICENSE /README.md
  git -C $D fetch -q --depth 1 --filter=blob:none origin $REV; git -C $D checkout -q FETCH_HEAD
fi; fi
if [ "$(uname)" = Darwin ]; then
  (cd $D && MACOSX_DEPLOYMENT_TARGET=26.0 cargo build -q --release --features c-api)
  clang -O2 -mmacosx-version-min=26.0 -I$D/include voice/main.c $D/target/release/libtinyasr.a -o .build/paddeck-voice
else
  (cd $D && cargo build -q --release --features c-api)
  gcc -std=gnu17 -O2 -Wall -Wextra -Werror -fPIE -pie -fstack-protector-strong -Wl,-z,relro,-z,now -I$D/include voice/main.c $D/target/release/libtinyasr.a -o .build/paddeck-voice -lpthread -lm -ldl
fi
strip .build/paddeck-voice
