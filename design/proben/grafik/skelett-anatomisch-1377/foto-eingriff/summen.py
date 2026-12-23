# summen.py <ordner mit crossbow_skeleton_*> <ziel>: Pruefsummenliste mit den Summen dieser Modelle schreiben.
import sys,hashlib,os
q,ziel=sys.argv[1:3]; out=[]
raw=open("assets/models/models.sha256",encoding="utf-8",newline="").read(); nl="\r\n" if "\r\n" in raw else "\n"
for z in raw.split(nl):
    n=z.split(" ")[-1]
    if n.startswith("crossbow_skeleton_"):
        d=open(os.path.join(q,n),"rb").read(); z=f"{hashlib.sha256(d).hexdigest()} {len(d)} {n}"
    out.append(z)
open(ziel,"w",encoding="utf-8",newline="").write(nl.join(out))
