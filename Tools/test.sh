# usage: test.sh [name filter]  : runs the package's edit-mode tests; prints the failures and a count
F="--filter LazyDude.Tests --filter-type Assembly"; [ -n "$1" ] && F="--filter $1"
cd "$(dirname "${BASH_SOURCE[0]}")/.."; P="$(pwd -W)"
diff -rq Assets/Arena "Packages/com.lazydude.framework/Samples~/Arena" || echo "The Arena was not saved into the package: LazyDude Project > Save Arena Into the Package"
unity command --project-path "$P" --no-banner --timeout 300 test run --format json -- $F 2>&1 | python -X utf8 -c "
import json,sys
passed=failed=0
for line in sys.stdin:
    try: r=json.loads(line)
    except ValueError: print(line.rstrip()[:1500]); continue
    if 'fullName' not in r: print(line.rstrip()[:600]); continue
    if r['status']=='Passed': passed+=1
    else: failed+=1; print(r['status'],r['fullName'],'\n   ',(r['message'] or '')[:900],'\n   ',(r['stackTrace'] or '')[:500])
print(passed,'passed,',failed,'failed'); sys.exit(failed>0 or passed==0)"
