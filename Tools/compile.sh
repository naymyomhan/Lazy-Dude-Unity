cd "$(dirname "${BASH_SOURCE[0]}")/.."; P="$(pwd -W)"; U="unity command --project-path $P --timeout 580"
$U script recompile >/dev/null 2>&1
for i in $(seq 60); do sleep 1; r=$($U script recompile_status --format json 2>&1); echo "$r" | grep -qE '"(isCompiling|compiling)": ?true|"state": ?"(compiling|pending|running)"' || echo "$r" | grep -qE "\"status\": *\"(triggered|compiling|reloading|pending|queued)\"" || break; done
echo "$r" | python -X utf8 Tools/errs.py
