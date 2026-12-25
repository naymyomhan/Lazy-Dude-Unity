# usage: test.sh <Fight|Guard|Stab|Rest|Load>  : plays one scenario of the Arena sample in the open editor; the Arena scene must be open.
cd "$(dirname "${BASH_SOURCE[0]}")/../.."; P="$(pwd -W)"; mkdir -p _Output/arena; U="unity command --project-path $P --no-banner --timeout 60"; T="Tools/arena/Test.cs"; go(){ $U script run -- --file $T --entry ArenaTest.$1 2>&1 | grep -vE "^(diag|compileMs|exec|assembly)"; }
ready(){ unity status --until-ready --project-path "$P" >/dev/null 2>&1; }
$U editor.playmode stop >/dev/null 2>&1; ready; go Mute; [ "$1" = Load ] || go Forget; $U console clear >/dev/null 2>&1; rm -f _Output/arena/test.txt
$U editor.playmode start >/dev/null 2>&1; ready; sleep 1; go Test$1
for i in $(seq 240); do sleep .5; grep -qE "DONE|EXCEPTION" _Output/arena/test.txt 2>/dev/null && break; done; cat _Output/arena/test.txt
$U console get --format json -- --level error 2>/dev/null | python -X utf8 -c "
import sys,json
t=sys.stdin.read(); i=t.find('{'); d=json.JSONDecoder().raw_decode(t[i:])[0] if i>=0 else {'entries':[]}
print('errors:',len(d['entries']))
for e in d['entries'][:6]: print(e['message'][:400], '|', (e.get('stackTrace') or '')[:300])"
$U editor.playmode stop >/dev/null 2>&1; ready; go Unmute
