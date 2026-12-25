import bpy
rows = []
for o in bpy.data.collections["Board"].objects:
    if o.name.startswith("Cell_"):
        x, y = int(o.name[5]), int(o.name[6])
        rows.append((x, y, int(o.data.name.split("_")[-1][:2])))
rows.sort()
print(";".join(f"{x},{y},{v}" for x, y, v in rows))
