"""Retopologize the TRELLIS well. Sample the inner and outer walls and coping
from the dense mesh; discard the hallucinated floor across the opening.
Run before courtyard.py with the TRELLIS Python environment.
"""
from pathlib import Path
import numpy as np
from scipy import ndimage
import trimesh

src = Path(__file__).resolve().parents[3] / "AgentScripts/gpt3H"
v = trimesh.load(src / "Well_raw.ply", process=False).vertices
r = np.linalg.norm(v[:, :2], axis=1)
z = v[:, 2]
n = 560
az = (np.arctan2(v[:, 1], v[:, 0]) / (2*np.pi) * n).round().astype(int) % n


def sample(axis, values, start, end, rows, valid, outer=True):
    """Sample a cylindrical range map and interpolate gaps between visible surfaces."""
    index = np.rint((axis - start) / (end - start) * (rows-1)).astype(int)
    use = valid & (index >= 0) & (index < rows)
    data = np.full((n, rows), -np.inf)
    np.maximum.at(data, (az[use], index[use]), values[use] if outer else -values[use])
    mask = ~np.isfinite(data)
    nearest = ndimage.distance_transform_edt(mask, return_distances=False, return_indices=True)
    data = data[tuple(nearest)]
    return ndimage.gaussian_filter(data if outer else -data, (.88, .75), mode=('wrap','nearest'))


bottom, shoulder = -.237, .216
wall = np.linspace(bottom, shoulder, 96)
outside = sample(z, r, bottom, shoulder, len(wall), r > .406)
inside = sample(z, r, bottom, shoulder, len(wall), r < .37, False)
cap = np.linspace(.477, .317, 40)
top = sample(r, z, cap[0], cap[-1], len(cap), z > .15)
top = np.maximum(top, shoulder + .009)
radius = np.concatenate((outside, np.tile(cap, (n, 1)), inside[:, ::-1]), axis=1)
height = np.concatenate((np.tile(wall, (n, 1)), top, np.tile(wall[::-1], (n, 1))), axis=1)
a = np.arange(n)[:, None] * (2*np.pi/n)
points = np.stack((radius*np.cos(a), radius*np.sin(a), height), axis=2)
indices = np.arange(radius.size).reshape(radius.shape)
right = np.roll(indices, -1, axis=0)
quads = np.stack((indices, right, np.roll(right, -1, axis=1), np.roll(indices, -1, axis=1)), axis=2)
m = trimesh.Trimesh(points.reshape(-1, 3), quads.reshape(-1, 4), process=False)
assert m.is_watertight and m.euler_number == 0
print(m.bounds, len(m.faces), m.volume)
m.export(src / "Well_ring.ply")
