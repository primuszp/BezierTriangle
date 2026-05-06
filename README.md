<div align="center">

![Bézier Triangle demo](docs/pn_triangle.gif)

# Bézier Triangle

**Interactive OpenGL demo — cubic PN triangles with G² boundary blending**

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![OpenTK](https://img.shields.io/badge/OpenTK-4.x-brightgreen)](https://opentk.net/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

</div>

---

## Overview

This project implements the boundary-blending technique for cubic Bézier triangles described in:

> Lee, Chang-Ki; Hwang, Hae-Do; Yoon, Seung-Hyun.
> **"Bézier Triangles with G² Continuity across Boundaries."**
> *Symmetry* 8(3):13, 2016.
> [DOI 10.3390/sym8030013](https://doi.org/10.3390/sym8030013)

Standard PN triangles achieve only G⁰ continuity across shared edges — adjacent patches meet in position but not in tangent plane. This demo adds a **local blending region** around each shared edge that smoothly interpolates between the two adjacent Bézier patches, achieving G² visual continuity while preserving the ability to represent sharp features by simply setting the blend extent to zero.

---

## Features

| Feature | Details |
|---|---|
| PN triangle patches | Cubic Bézier evaluation, 10 control points per patch |
| Quadratic normal field | Per-vertex averaged normals, quadratic interpolation |
| G² boundary blending | Quintic blend profile, piecewise blend radius r(s) |
| Sharp feature control | Per-edge blend extent `h`; set `h = 0` for a crease |
| Live controls | Orbit / pan / zoom, toggle blend, wireframe, normals |
| Tested geometry | Unit tests for patch evaluation, adjacency, blend weights |

---

## Math

### PN Triangle Patch

Each mesh triangle becomes a cubic Bézier triangle evaluated in barycentric coordinates (u, v, w), u + v + w = 1:

```
S(u,v,w) = b300·u³ + b030·v³ + b003·w³
         + 3·b210·u²v + 3·b120·uv² + 3·b021·v²w
         + 3·b012·vw² + 3·b201·u²w + 3·b102·uw²
         + 6·b111·uvw
```

The 10 control points are derived from the mesh vertices and vertex normals following Vlachos et al. The interior point b₁₁₁ is lifted to preserve curvature. The normal field uses an independent quadratic patch:

```
N(u,v,w) = n200·u² + n020·v² + n002·w²
         + 2·n110·uv + 2·n011·vw + 2·n101·uw
```

### Boundary Blending (Lee et al. 2016)

For a point P = (u, v, w) inside a triangle, let `edgeIndex` be the index of the smallest barycentric coordinate (closest edge). The blend region around that edge is parameterized by:

- **s** — arc-length projection of P onto the shared edge
- **d** — perpendicular distance from P to the edge axis
- **r(s)** — the piecewise blend-region radius from the paper (§4.2), controlled by user parameter `h`

The blend weight is:

```
t = 0.5 · (1 − d / r(s))        [t ∈ 0 … 0.5, zero outside the region]

blend(t) = 6t⁵ − 15t⁴ + 10t³   [quintic smoothstep; 0 at boundary, 0.5 at edge]
```

The blended surface position is then:

```
S_blend = lerp(S_base, S_neighbor, blend)
```

where `S_neighbor` is the adjacent patch evaluated at the corresponding barycentric coordinates (mapped via the shared edge). At `blend = 0` (outside) the base patch is unchanged; at `blend = 0.5` (on the shared edge) the result is the midpoint between the two patches — ensuring G⁰ continuity and smooth normal interpolation across the seam.

### Continuity

| Location | Continuity |
|---|---|
| Triangle interior | C∞ (polynomial) |
| Shared edge (blend enabled) | G² visual continuity |
| Shared edge (blend disabled, h = 0) | G⁰ (sharp crease) |
| Mesh vertices | G¹ |

---

## Controls

| Input | Action |
|---|---|
| `LMB` drag | Orbit camera |
| `RMB` drag | Pan camera |
| `MMB` drag / Scroll | Zoom |
| `+` / `PageUp` | Increase subdivision detail |
| `-` / `PageDown` | Decrease subdivision detail |
| `H` / `[` `]` | Decrease / increase blend extent h |
| `B` | Toggle boundary blending |
| `C` | Toggle control net |
| `N` | Toggle normal vectors |
| `G` | Toggle grid |
| `R` | Reset camera |
| `Esc` | Exit |

---

## Build & Run

**Requirements:** .NET 8 SDK

```bash
# Build
dotnet build

# Run
dotnet run --project BezierTriangle.Modern

# Test
dotnet test
```

---

## Project Layout

```
BezierTriangle.Modern/
├── BezierTriangleWindow.cs          # Window, render loop, input, UI
├── Camera/
│   └── OrbitCamera.cs               # Orbit / pan / zoom camera
├── Geometry/
│   ├── PnTrianglePatch.cs           # Cubic PN triangle evaluation
│   ├── BlendedPatchNetwork.cs       # G² boundary blending between patches
│   └── DemoPatchFactory.cs          # Sample mesh construction
└── Rendering/
    ├── MeshBuffer.cs                # OpenGL vertex / index buffers
    ├── ShaderProgram.cs             # GLSL shader wrapper
    └── VertexTypes.cs               # LitVertex layout

BezierTriangle.Modern.Tests/
└── GeometryTests.cs                 # Patch eval, adjacency, blend weight tests

docs/
└── pn_triangle.gif                  # Demo animation
```

---

## Reference

- Lee, C.-K.; Hwang, H.-D.; Yoon, S.-H. *Bézier Triangles with G² Continuity across Boundaries.* Symmetry 2016, 8, 13. https://doi.org/10.3390/sym8030013
- Vlachos, A. et al. *Curved PN Triangles.* ACM I3D 2001.
