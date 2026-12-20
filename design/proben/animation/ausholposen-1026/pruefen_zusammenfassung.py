import re,collections,sys
d=collections.defaultdict(list)
for l in open(sys.argv[1],encoding="utf-8"):
    m=re.match(r"t=\s*(\d+)",l)
    if not m: continue
    t=int(m.group(1))
    for a,b,n in re.findall(r"(\w+) in (\w+): (\d+)",l): d[(a,b)].append((t,int(n)))
for k,v in d.items(): print(k,v[0][0],"-",v[-1][0],"max",max(n for _,n in v),"ticks",len(v))
