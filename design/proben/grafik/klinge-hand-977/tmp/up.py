import bpy,numpy as np
i=bpy.data.images.load("D:/Game/.claude/worktrees/grafik-977/assets/models/blade.png")
w,h=i.size;a=np.array(i.pixels[:]).reshape(h,w,4)[...,:3]*255
big=np.repeat(np.repeat(a,6,0),6,1)/255
o=bpy.data.images.new("x",w*6,h*6);o.pixels=np.concatenate([big,np.ones((h*6,w*6,1))],2).ravel();o.filepath_raw="D:/Game/.claude/worktrees/grafik-977/design/proben/grafik/klinge-hand-977/tmp/atlas.png";o.file_format="PNG";o.save()
print("colors",len({tuple(p) for p in a.reshape(-1,3).round()}),w,h)
