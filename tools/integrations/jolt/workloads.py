"""Write identical metre/kilogram toy workloads for the two offline physics runners."""
from pathlib import Path
import sys

def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    floor = "box 0 -1 0 100 2 100 0 0 0 0 0"
    def body(x, y, z, sx, sy, sz, mass, velocity=(0, 0, 0), shape="box", continuous=0):
        values = (x, y, z, sx, sy, sz, mass, *velocity, continuous)
        return shape + " " + " ".join(f"{value:.4f}" for value in values)
    def save(name, objects):
        (directory / (name + ".scene")).write_text("\n".join([floor] + objects) + "\n")
    barrier = body(0, 1.5, 0, 12, 3, .3, 0)
    save("chassis_barrier", [barrier, body(0, .7, -9, 1.8, 1.1, 4.1, 1150, (0, 0, 14))])
    save("falling_bodies", [body(x * 1.5, 4 + (x + z) % 5, z * 1.5, .8, .8, .8, 2)
                           for x in range(-6, 7) for z in range(-6, 7)])
    save("crate_stack", [body(x * 1.02, .52 + h * 1.04, z * 1.02, 1, 1, 1, 20)
                         for h in range(8) for z in range(4) for x in range(4)])
    save("loose_debris", [body(x * .67, 3 + h * .26, z * .57, .64, .24, .54, 3,
                              (x * .4, h * .15, z * .38)) for h in range(4)
                         for x in range(-3, 4) for z in range(-2, 3)])
    save("thrown_props", [barrier] + [body(x * .65, 1.5, -4, .30, .30, .30, .4,
                                           (0, 3, 10), "sphere") for x in range(-6, 7)])
    stairs = [body(0, (8-i)*.15, i*.8, 8, (8-i)*.3, .8, 0) for i in range(8)]
    # Five rigid segments and a head. Each joint anchor is expressed in world coordinates.
    segments = [(0,4.05,0,.48,.77,.26),(0,4.7,0,.29,.35,.29),
                (-.39,4.06,0,.23,.65,.22),(.39,4.06,0,.23,.65,.22),
                (-.15,3.3,0,.24,.7,.23),(.15,3.3,0,.24,.7,.23)]
    pelvis = 1 + len(stairs)
    torso = [body(*s, 5, (0,0,2.4)) for s in segments]
    joints = [f"joint {pelvis} {pelvis+i} {x} {y} 0" for i,(x,y) in enumerate(
        [(0,4.48),(-.26,4.30),(.26,4.30),(-.14,3.68),(.14,3.68)],1)]
    save("jointed_fall", stairs + torso + joints)
    save("mixed_props", [body(x*1.05, .65+h*1.12, z*1.05, .64, .64, .64, 2,
                              (.15*z,0,.1*x), "sphere" if (x+z+h)%2 else "box")
                         for h in range(4) for x in range(7) for z in range(7)])
    save("continuous_ball", [barrier, body(0,1.2,-3,.12,.12,.12,.1,(0,0,90),"sphere",1)])

if __name__ == "__main__":
    write(Path(sys.argv[1]))
