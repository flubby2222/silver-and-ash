import json, struct, sys
def load(p):
    b = open(p, "rb").read()
    jl = struct.unpack_from("<I", b, 12)[0]
    j = json.loads(b[20:20 + jl])
    return j
for p in sys.argv[1:]:
    j = load(p)
    print(p)
    for n in j["nodes"]:
        if "mesh" in n:
            a = j["accessors"][j["meshes"][n["mesh"]]["primitives"][0]["attributes"]["POSITION"]]
            t = n.get("translation", [0, 0, 0])
            lo = [round(a["min"][i] + t[i], 2) for i in range(3)]
            hi = [round(a["max"][i] + t[i], 2) for i in range(3)]
            print(f"  {n['name']:14s} min {lo} max {hi}")
