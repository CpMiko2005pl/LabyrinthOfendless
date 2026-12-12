"""Run a single offline TRELLIS.2 shape pass on Turing, outside the UI."""
import argparse
import itertools
import os
from pathlib import Path
import sys

import psutil


def install_turing_ops(torch):
    from trellis2.modules.sparse.conv import conv_flex_gemm
    from o_voxel.convert import flexible_dual_grid

    # Batch and three coordinates, with room for the halo of the 512 grid.
    def keys(c):
        c = c.long()
        return ((c[:, 0] * 2048 + c[:, 1]) * 2048 + c[:, 2]) * 2048 + c[:, 3]

    def lookup(index, k):
        ordered, rows = index
        i = torch.searchsorted(ordered, k).clamp(max=len(ordered) - 1)
        return torch.where(ordered[i] == k, rows[i], -1)

    def conv(x, coords, shape, w, bias, cache, dilation):
        out = x.new_zeros((len(x), len(w)))
        if cache is None:
            k = keys(coords)
            index = k.sort()
            cache = []
            ranges = [range(-(d // 2), d // 2 + 1) for d in w.shape[1:4]]
            for a, b, c in itertools.product(*ranges):
                offset = a * dilation[0] * 2048**2 + b * dilation[1] * 2048 + c * dilation[2]
                cache.append(lookup(index, k + offset).int())
        weights = w.flatten(1, 3)
        for i, ids in enumerate(cache):
            for rows in torch.where(ids >= 0)[0].split(32768):
                out[rows] += torch.nn.functional.linear(x[ids[rows].long()], weights[:, i, :])
        if bias is not None:
            out += bias
        return out, cache

    table = None

    def insert(a, b, coords, *dims):
        nonlocal table
        table = keys(coords).sort()

    def get(a, b, coords, *dims):
        return lookup(table, keys(coords)).int()

    conv_flex_gemm.sparse_submanifold_conv3d = conv
    flexible_dual_grid._C.hashmap_insert_3d_idx_as_val_cuda = insert
    flexible_dual_grid._C.hashmap_lookup_3d_cuda = get


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("image", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--base", type=Path, default=Path("F:/AI/ComfyUI-Easy-Install/ComfyUI"))
    parser.add_argument("--seed", type=int, default=1977)
    parser.add_argument("--min-ram", type=float, default=12.0, help="GiB of available RAM required before the GPU is touched")
    args = parser.parse_args()
    src, dest, base = args.image.resolve(), args.output.resolve(), args.base.resolve()
    if not src.is_file() or dest.suffix.lower() != ".ply" or dest.exists():
        parser.error("Provide an existing image and a new .ply path")
    available = psutil.virtual_memory().available / 2**30
    if available < args.min_ram:
        sys.exit(f"Only {available:.2f} GiB available, need {args.min_ram:g} GiB. GPU untouched.")

    os.chdir(base / "models")
    sys.path[:0] = [str(base), str(base / "custom_nodes/ComfyUI-Trellis2")]
    os.environ.update(ATTN_BACKEND="sdpa", SPARSE_ATTN_BACKEND="xformers",
                      HF_HUB_OFFLINE="1", PYTORCH_CUDA_ALLOC_CONF="expandable_segments:True")
    import torch
    import trimesh
    from PIL import Image
    torch.cuda.set_per_process_memory_fraction(0.64)
    from trellis2.pipelines.trellis2_image_to_3d import Trellis2ImageTo3DPipeline
    from comfy.utils import ProgressBar
    from trellis2.modules.sparse import config

    config.set_attn_backend("xformers")
    install_turing_ops(torch)
    pipe = Trellis2ImageTo3DPipeline.from_pretrained(
        "microsoft/TRELLIS.2-4B", keep_models_loaded=False)
    pipe.low_vram = True
    pipe.cuda()

    # Skip CuMesh.fill_holes. Return the raw shape meshes to the caller.
    def decode(shape, texture, resolution, **kwargs):
        return pipe.decode_shape_slat(shape, resolution, use_tiled=False)[0]

    pipe.decode_latent = decode
    with Image.open(src) as image, torch.no_grad():
        mesh = pipe.run(image=image.convert("RGBA"), seed=args.seed, pipeline_type="512",
                        preprocess_image=True, generate_texture_slat=False,
                        use_tiled=False, max_views=1,
                        pbar=ProgressBar(4), sparse_structure_sampler_params=dict(steps=10),
                        shape_slat_sampler_params=dict(steps=10))[0]
    result = trimesh.Trimesh(mesh.vertices.cpu().numpy(), mesh.faces.cpu().numpy(), process=False)
    dest.parent.mkdir(parents=True, exist_ok=True)
    result.export(dest)
    print(dest, len(result.faces), "triangles", result.bounds,
          torch.cuda.max_memory_reserved() // 1048576, "MiB reserved")


if __name__ == "__main__":
    main()
