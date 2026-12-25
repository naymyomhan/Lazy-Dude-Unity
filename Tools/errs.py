import sys,json
t=sys.stdin.read()
try: d=json.loads(t[t.index('{'):])
except ValueError: sys.exit(t[:2000])
print(d['status'],len(d['errors']),'errors')
for e in d['errors'][:30]: print(json.dumps(e)[:330])
