import importlib.util,numpy as np,sys
spec=importlib.util.spec_from_file_location("lb","tools/hud/hud_lebensbalken.py");lb=importlib.util.module_from_spec(spec);spec.loader.exec_module(lb)
d=sys.argv[1];out=sys.argv[2]
def ld(p): return lb.read_png(p)
def bg(im,col=(48,80,150)):
    g=np.zeros(im.shape[:2]+(4,),np.uint8);g[...,:3]=col;g[...,3]=255;a=im[...,3:4]/255.
    g[...,:3]=(g[...,:3]*(1-a)+im[...,:3]*a).astype(np.uint8);return g
rows=[]
psnr={}
for pre in ("alt","neu"):
    s=bg(ld(f"{d}/g3/{pre}_s.png"));v=bg(ld(f"{d}/g3/{pre}_v.png"))
    k=np.kron(ld(f"{d}/k/{pre}_k.png"),np.ones((3,3,1),np.uint8));k=bg(k)
    H=300;kk=np.zeros((H,k.shape[1],4),np.uint8);kk[...,:3]=(22,19,30);kk[...,3]=255;y=(H-k.shape[0])//2;kk[y:y+k.shape[0]]=k
    rows.append(np.concatenate([s,v,kk],axis=1))
o=np.concatenate([rows[0],np.zeros((6,rows[0].shape[1],4),np.uint8)+255,rows[1]],axis=0)
lb.write_png(out,o)
for n in ("s","v"):
    a=ld(f"{d}/g3/alt_{n}.png")[...,:3].astype(float);b=ld(f"{d}/g3/neu_{n}.png")[...,:3].astype(float)
    mse=((a-b)**2).mean();print(n,"PSNR",round(10*np.log10(255**2/mse),1))
a=ld(f"{d}/k/alt_k.png")[...,:3].astype(float);b=ld(f"{d}/k/neu_k.png")[...,:3].astype(float);mse=((a-b)**2).mean();print("karte PSNR",round(10*np.log10(255**2/mse),1))
