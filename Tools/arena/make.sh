# usage: make.sh <Class.Method> [lines]  : runs one of the makers of the Arena sample (ArenaModel.Make, ArenaClips.Make ...)
# in the open editor. They work on Assets/Arena.
cd "$(dirname "${BASH_SOURCE[0]}")/../.."; P="$(pwd -W)"; mkdir -p _Output/arena; f="_Output/arena_maker.cs"
cat Tools/arena/Arena*.cs | tr -d '\r' | grep -E '^using [A-Za-z.]+;' | sort -u > $f
cat Tools/arena/Arena*.cs | tr -d '\r' | grep -vE '^using [A-Za-z.]+;' >> $f
unity command --project-path "$P" --no-banner --timeout 300 script run -- --file $f --entry $1 2>&1 | grep -vE "^(diag|compileMs|exec|assembly)" | head -${2:-30}
