use super::geometry::{MeshData, MeshVertex};
use glam::{Mat3, Mat4, Vec2, Vec3};
use std::f32::consts::{FRAC_PI_2, TAU};

/// Exact 1:1 IEC 60094-1 Compact Cassette physical metric scale:
/// 1 mm = 0.0164 scene units (100.4 mm = 1.6466 units, 63.8 mm = 1.0463 units, 9.0 / 11.1 mm thickness).
/// Upright coordinate space: XY plane facing +Z (Side A front = +Z, Side B rear = -Z, +Y top, -Y bottom head mouth).
pub const CASS_MM: f32 = 0.0164;
const MM: f32 = CASS_MM;

/// Raw full cassette width & height in scene units (`100.4 mm`, `63.8 mm`).
pub const CASSETTE_WIDTH_UNITS: f32 = 100.4 * MM;
pub const CASSETTE_HEIGHT_UNITS: f32 = 63.8 * MM;

/// Exact physical radii (in mm) for zero-slip kinematic coupling `v = omega * R`:
pub const REEL_LEFT_PACK_RADIUS_MM: f32 = 17.50;
pub const REEL_RIGHT_PACK_RADIUS_MM: f32 = 13.90;
pub const GUIDE_ROLLER_RADIUS_MM: f32 = 3.30;
pub const SIDE_IDLER_RADIUS_MM: f32 = 4.40;
pub const CENTER_IDLER_RADIUS_MM: f32 = 3.70;

/// IEC 60094-1 Reel Hub Centers: 42.5 mm center-to-center spacing (±21.25 mm), +2.20 mm Y center.
pub const CASSETTE_LEFT_REEL: Vec3 = Vec3::new(-21.25 * MM, 2.20 * MM, 0.0);
pub const CASSETTE_RIGHT_REEL: Vec3 = Vec3::new(21.25 * MM, 2.20 * MM, 0.0);

/// Internal Smooth Cylindrical Flanged Guide Rollers: (±41.60 mm, -24.80 mm, 0.0).
/// Placed near the true lower corners so the exiting tape (`y = -28.15 .. -29.80 mm`) passes
/// cleanly `2.5+ mm` BELOW all alignment-pin sleeves (`y = -24.20 mm`) and capstan sleeves (`y = -24.20 mm`)!
pub const CASSETTE_LEFT_ROLLER: Vec3 = Vec3::new(-41.60 * MM, -24.80 * MM, 0.0);
pub const CASSETTE_RIGHT_ROLLER: Vec3 = Vec3::new(41.60 * MM, -24.80 * MM, 0.0);

/// Internal Secondary Idler Gears (meshed between reels, guide rollers & center tensioner)
pub const CASSETTE_LEFT_IDLER: Vec3 = Vec3::new(-35.20 * MM, -14.20 * MM, 0.0);
pub const CASSETTE_RIGHT_IDLER: Vec3 = Vec3::new(35.20 * MM, -14.20 * MM, 0.0);
pub const CASSETTE_CENTER_IDLER: Vec3 = Vec3::new(0.0 * MM, -11.80 * MM, 0.0);

/// Physically Rigorous, Collision-Free 1:1 Colored-Transparent Compact Cassette:
/// - **Zero Interpenetration Anywhere**:
///   1) Analytical circle-to-circle common tangents (`outer_tangent_angle`) connect both tape packs to both guide rollers,
///   2) 12-segment circular arcs wrap the `3.81 mm` tape smoothly around the outer barrels of both guide rollers and guide pins,
///   3) Bottom chamber bridges sit strictly on the front & back outer walls (`|z| ∈ [2.35..4.45 mm]`), leaving a `4.70 mm` wide
///      open central tape channel (`z ∈ [-2.35..+2.35 mm]`) so the `3.81 mm` (`±1.905 mm`) tape NEVER touches a solid wall!
///   4) All capstan & alignment sleeves (`y = -24.20 mm`) sit `2.5–3.0 mm` above the bottom tape path (`y = -28.7..-29.8 mm`).
/// - **Side-B (`-Z`) Ultra-HD GPU SDF-Masked Center-Cropped Rectangular Cover (`90.0 x 46.0 mm` at `y ∈ [-16.5..+29.5 mm]`)**:
///   Samples the full-resolution `1:1` square album cover directly via GPU UV-window masking (`Mode 12`) with zero blur!
pub struct CassetteMeshes {
    /// Internal CNC perimeter skeleton, upper dust-guard arcs & top write-protect tabs
    pub internal_skeleton: MeshData,
    /// Internal recessed corner dowel pillars & hollow capstan/alignment sleeves (`z ∈ [-3.6..+3.6 mm]`, cover-harmonized alloy)
    pub internal_fasteners: MeshData,
    /// Compact internal dark mu-metal magnetic shield core (`(0, -26.1 mm, 0)`)
    pub internal_dark: MeshData,
    /// Internal stainless roller axles & 4 smooth cylindrical tape-guide pins
    pub internal_pins_chrome: MeshData,
    /// Slim beryllium-copper pressure-pad leaf spring & machined brass roller bushings
    pub copper_brass: MeshData,
    /// Compact velvet felt pressure pad resting flush against the `+Y` back face of the tape (`y = -28.80 mm`)
    pub pressure_pad_felt: MeshData,
    /// Mathematically collision-free `3.81 mm` ferric-cobalt magnetic tape ribbon
    pub tape_ribbon_path: MeshData,

    /// Rear opaque anodized metallic shell half
    pub shell_rear_crystal: MeshData,
    /// Front unified coplanar opaque anodized metallic shell half with dual recessed 1:1 cover pockets (glides on open!)
    pub shell_front_crystal: MeshData,
    /// Fixed creamy-white (`#F5F0E6`) structural accents (single center bore ring per cover, 2 capstan rings & sealed counter grille)
    pub cream_accents: MeshData,

    /// Side-A (`+Z`) Twin Full Uncropped 1:1 Square Front Covers (`38 x 38 mm`) recessed slightly inside front face (`z = +4.18 mm`)
    pub cover_square_front: MeshData,
    /// Side-B (`-Z`) Expanded Ultra-HD SDF-Masked Center-Cropped Cover (`95.6 x 59.6 mm`)
    pub back_masked_cover: MeshData,

    /// Spinning 3-Spoke Open-Reel Anodized Metallic Flanges (`Ø 35.8 mm`, inner clearance `±2.00 mm` around `±1.905 mm` tape!)
    pub reel_metallic_flange: MeshData,
    /// Spinning Smooth-Outer-Barrel Hub (`R_out = 10.0 mm`) with 6 Inward IEC Bore Splines (`R_bore = 5.5 mm`)
    pub reel_splined_hub: MeshData,
    /// Flush recessed C-clamp anchor ring (`R = 8.2..9.85 mm`)
    pub reel_clamp_accent: MeshData,
    /// Spinning Left Supply Magnetic Tape Pancake (`R = 10.0..17.5 mm`)
    pub tape_pack_left: MeshData,
    /// Spinning Right Take-Up Magnetic Tape Pancake (`R = 10.0..13.9 mm`)
    pub tape_pack_right: MeshData,
    /// Spinning Smooth-Barrel Flanged POM Corner Guide Roller (`R_barrel = 3.30 mm`, local `(0,0,0)`)
    pub guide_roller: MeshData,
    /// Spinning Side Idler Gear (`R = 4.40 mm`, 14 machined teeth)
    pub idler_gear_side: MeshData,
    /// Spinning Central Tension Idler Gear (`R = 3.70 mm`, 12 machined teeth)
    pub idler_gear_center: MeshData,
}

fn empty_mesh() -> MeshData {
    MeshData {
        vertices: Vec::new(),
        indices: Vec::new(),
    }
}

fn append_mesh(dst: &mut MeshData, src: &MeshData, xf: Mat4) {
    let base = dst.vertices.len() as u16;
    let n_mat = Mat3::from_mat4(xf).inverse().transpose();
    let flip_winding = xf.determinant() < 0.0;

    for v in &src.vertices {
        let p = xf.transform_point3(Vec3::from_array(v.pos));
        let n = (n_mat * Vec3::from_array(v.normal)).normalize_or_zero();
        dst.vertices.push(MeshVertex {
            pos: p.to_array(),
            normal: n.to_array(),
            uv: v.uv,
        });
    }
    for tri in src.indices.chunks_exact(3) {
        let i0 = base + tri[0];
        let i1 = base + tri[1];
        let i2 = base + tri[2];
        if flip_winding {
            dst.indices.extend_from_slice(&[i0, i2, i1]);
        } else {
            dst.indices.extend_from_slice(&[i0, i1, i2]);
        }
    }
}

#[allow(clippy::too_many_arguments)]
fn push_quad_checked(
    verts: &mut Vec<MeshVertex>,
    indices: &mut Vec<u16>,
    p0: Vec3,
    p1: Vec3,
    p2: Vec3,
    p3: Vec3,
    n0: Vec3,
    n1: Vec3,
    n2: Vec3,
    n3: Vec3,
    uv0: [f32; 2],
    uv1: [f32; 2],
    uv2: [f32; 2],
    uv3: [f32; 2],
) {
    let base = verts.len() as u16;
    verts.push(MeshVertex { pos: p0.to_array(), normal: n0.to_array(), uv: uv0 });
    verts.push(MeshVertex { pos: p1.to_array(), normal: n1.to_array(), uv: uv1 });
    verts.push(MeshVertex { pos: p2.to_array(), normal: n2.to_array(), uv: uv2 });
    verts.push(MeshVertex { pos: p3.to_array(), normal: n3.to_array(), uv: uv3 });

    let avg_n = (n0 + n1 + n2 + n3).normalize_or_zero();
    let face_n = (p1 - p0).cross(p2 - p0);
    if face_n.dot(avg_n) >= 0.0 {
        indices.extend_from_slice(&[base, base + 1, base + 2, base, base + 2, base + 3]);
    } else {
        indices.extend_from_slice(&[base, base + 2, base + 1, base, base + 3, base + 2]);
    }
}

/// Beveled box with crisp edge chamfers (aligned to XYZ).
fn build_chamfer_box(sx: f32, sy: f32, sz: f32, bevel: f32) -> MeshData {
    let b = bevel.min(sx * 0.22).min(sy * 0.22).min(sz * 0.22);
    let hx = sx * 0.5;
    let hy = sy * 0.5;
    let hz = sz * 0.5;
    let ix = hx - b;
    let iy = hy - b;
    let iz = hz - b;

    let mut m = empty_mesh();
    let z_levels = [-hz, -iz, iz, hz];
    let scales = [(ix, iy), (hx, hy), (hx, hy), (ix, iy)];
    let corner_dirs = [
        Vec2::new(1.0, 1.0),
        Vec2::new(-1.0, 1.0),
        Vec2::new(-1.0, -1.0),
        Vec2::new(1.0, -1.0),
    ];

    let mut ring_pts: Vec<Vec<(Vec3, Vec3, f32)>> = Vec::new();
    for r in 0..4 {
        let z = z_levels[r];
        let (rx, ry) = scales[r];
        let nz = if r == 0 { -0.6 } else if r == 3 { 0.6 } else { 0.0 };
        let mut pts = Vec::new();
        for (ci, cd) in corner_dirs.iter().enumerate() {
            let cx = cd.x * (rx - b);
            let cy = cd.y * (ry - b);
            let a0 = (ci as f32) * FRAC_PI_2;
            for step in 0..=2 {
                let a = a0 + (step as f32 / 2.0) * FRAC_PI_2;
                let (sa, ca) = a.sin_cos();
                let px = cx + ca * b;
                let py = cy + sa * b;
                let n = Vec3::new(ca, sa, nz).normalize();
                let u = (ci as f32 * 3.0 + step as f32) / 12.0;
                pts.push((Vec3::new(px, py, z), n, u));
            }
        }
        let first = pts[0];
        pts.push((first.0, first.1, 1.0));
        ring_pts.push(pts);
    }

    for r in 0..3 {
        let v0 = r as f32 / 3.0;
        let v1 = (r + 1) as f32 / 3.0;
        for i in 0..(ring_pts[r].len() - 1) {
            let (p00, n00, u0) = ring_pts[r][i];
            let (p10, n10, u1) = ring_pts[r][i + 1];
            let (p01, n01, _) = ring_pts[r + 1][i];
            let (p11, n11, _) = ring_pts[r + 1][i + 1];
            push_quad_checked(
                &mut m.vertices,
                &mut m.indices,
                p00,
                p10,
                p11,
                p01,
                n00,
                n10,
                n11,
                n01,
                [u0, v0],
                [u1, v0],
                [u1, v1],
                [u0, v1],
            );
        }
    }

    for (ring_idx, nz) in [(3usize, 1.0f32), (0usize, -1.0f32)] {
        let center_idx = m.vertices.len() as u16;
        let z = z_levels[ring_idx];
        let n = Vec3::new(0.0, 0.0, nz);
        m.vertices.push(MeshVertex {
            pos: [0.0, 0.0, z],
            normal: n.to_array(),
            uv: [0.5, 0.5],
        });
        let ring = &ring_pts[ring_idx];
        let start = m.vertices.len() as u16;
        for (p, _, _) in ring {
            m.vertices.push(MeshVertex {
                pos: p.to_array(),
                normal: n.to_array(),
                uv: [0.5 + p.x / sx, 0.5 - p.y / sy],
            });
        }
        for i in 0..(ring.len() as u16 - 1) {
            let p1 = ring[i as usize].0;
            let p2 = ring[(i + 1) as usize].0;
            let fn_dir = (p1 - Vec3::new(0.0, 0.0, z)).cross(p2 - Vec3::new(0.0, 0.0, z));
            if fn_dir.dot(n) >= 0.0 {
                m.indices.extend_from_slice(&[center_idx, start + i, start + i + 1]);
            } else {
                m.indices.extend_from_slice(&[center_idx, start + i + 1, start + i]);
            }
        }
    }

    m
}

/// Disc / annulus in XY plane extruded along Z.
fn build_xy_disc(inner_r: f32, outer_r: f32, z_thickness: f32, segments: u16) -> MeshData {
    let mut m = empty_mesh();
    let seg = segments.max(16);
    let hz = z_thickness * 0.5;

    for &nz in &[1.0f32, -1.0f32] {
        let z = hz * nz;
        let n = Vec3::new(0.0, 0.0, nz);
        for s in 0..seg {
            let a0 = (s as f32 / seg as f32) * TAU;
            let a1 = ((s + 1) as f32 / seg as f32) * TAU;
            let (s0, c0) = a0.sin_cos();
            let (s1, c1) = a1.sin_cos();

            let p00 = Vec3::new(c0 * inner_r, s0 * inner_r, z);
            let p10 = Vec3::new(c1 * inner_r, s1 * inner_r, z);
            let p11 = Vec3::new(c1 * outer_r, s1 * outer_r, z);
            let p01 = Vec3::new(c0 * outer_r, s0 * outer_r, z);

            let uv00 = [0.5 + c0 * (inner_r / outer_r) * 0.5, 0.5 - s0 * (inner_r / outer_r) * 0.5];
            let uv10 = [0.5 + c1 * (inner_r / outer_r) * 0.5, 0.5 - s1 * (inner_r / outer_r) * 0.5];
            let uv11 = [0.5 + c1 * 0.5, 0.5 - s1 * 0.5];
            let uv01 = [0.5 + c0 * 0.5, 0.5 - s0 * 0.5];

            push_quad_checked(
                &mut m.vertices,
                &mut m.indices,
                p00,
                p10,
                p11,
                p01,
                n,
                n,
                n,
                n,
                uv00,
                uv10,
                uv11,
                uv01,
            );
        }
    }

    for &(r, dir) in &[(outer_r, 1.0f32), (inner_r, -1.0f32)] {
        if r <= 1e-5 {
            continue;
        }
        for s in 0..seg {
            let a0 = (s as f32 / seg as f32) * TAU;
            let a1 = ((s + 1) as f32 / seg as f32) * TAU;
            let (s0, c0) = a0.sin_cos();
            let (s1, c1) = a1.sin_cos();
            let n0 = Vec3::new(c0 * dir, s0 * dir, 0.0);
            let n1 = Vec3::new(c1 * dir, s1 * dir, 0.0);
            let p00 = Vec3::new(c0 * r, s0 * r, -hz);
            let p10 = Vec3::new(c1 * r, s1 * r, -hz);
            let p11 = Vec3::new(c1 * r, s1 * r, hz);
            let p01 = Vec3::new(c0 * r, s0 * r, hz);
            push_quad_checked(
                &mut m.vertices,
                &mut m.indices,
                p00,
                p10,
                p11,
                p01,
                n0,
                n1,
                n1,
                n0,
                [s as f32 / seg as f32, 0.0],
                [(s + 1) as f32 / seg as f32, 0.0],
                [(s + 1) as f32 / seg as f32, 1.0],
                [s as f32 / seg as f32, 1.0],
            );
        }
    }

    m
}

/// Extrudes an angular sector `[a_start .. a_end]` between `r_in` and `r_out` along Z.
fn build_xy_sector(r_in: f32, r_out: f32, z_thickness: f32, a_start: f32, a_end: f32, steps: u16) -> MeshData {
    let mut m = empty_mesh();
    let st = steps.max(4);
    let hz = z_thickness * 0.5;

    for &nz in &[1.0f32, -1.0f32] {
        let z = hz * nz;
        let n = Vec3::new(0.0, 0.0, nz);
        for i in 0..st {
            let t0 = i as f32 / st as f32;
            let t1 = (i + 1) as f32 / st as f32;
            let a0 = a_start + (a_end - a_start) * t0;
            let a1 = a_start + (a_end - a_start) * t1;
            let (s0, c0) = a0.sin_cos();
            let (s1, c1) = a1.sin_cos();

            let p00 = Vec3::new(c0 * r_in, s0 * r_in, z);
            let p10 = Vec3::new(c1 * r_in, s1 * r_in, z);
            let p11 = Vec3::new(c1 * r_out, s1 * r_out, z);
            let p01 = Vec3::new(c0 * r_out, s0 * r_out, z);
            push_quad_checked(
                &mut m.vertices,
                &mut m.indices,
                p00,
                p10,
                p11,
                p01,
                n,
                n,
                n,
                n,
                [t0, 0.0],
                [t1, 0.0],
                [t1, 1.0],
                [t0, 1.0],
            );
        }
    }

    for &(ang, tang_sign) in &[(a_start, -1.0f32), (a_end, 1.0f32)] {
        let (sa, ca) = ang.sin_cos();
        let n = Vec3::new(-sa * tang_sign, ca * tang_sign, 0.0);
        let p00 = Vec3::new(ca * r_in, sa * r_in, -hz);
        let p10 = Vec3::new(ca * r_out, sa * r_out, -hz);
        let p11 = Vec3::new(ca * r_out, sa * r_out, hz);
        let p01 = Vec3::new(ca * r_in, sa * r_in, hz);
        push_quad_checked(&mut m.vertices, &mut m.indices, p00, p10, p11, p01, n, n, n, n, [0.0, 0.0], [1.0, 0.0], [1.0, 1.0], [0.0, 1.0]);
    }
    m
}

/// Builds a rectangular crystal plate `[x0..x1] x [y0..y1]` extruded `z_thickness` with a **TRUE CIRCULAR THROUGH-HOLE**
/// of radius `hole_r` centered at `(cx, cy)`.
fn build_rect_with_round_hole(
    x0: f32,
    y0: f32,
    x1: f32,
    y1: f32,
    cx: f32,
    cy: f32,
    hole_r: f32,
    z_thickness: f32,
    seg_per_side: usize,
) -> MeshData {
    let mut m = empty_mesh();
    let hz = z_thickness * 0.5;
    let st = seg_per_side.max(8);

    let total = st * 4;
    let mut outer_pts = Vec::with_capacity(total + 1);
    let mut inner_pts = Vec::with_capacity(total + 1);

    for i in 0..=total {
        let side = (i / st).min(3);
        let frac = if i == total { 0.0 } else { (i % st) as f32 / st as f32 };
        let (ox, oy) = if i == total {
            (x1, y0)
        } else {
            match side {
                0 => (x1, y0 + (y1 - y0) * frac),
                1 => (x1 - (x1 - x0) * frac, y1),
                2 => (x0, y1 - (y1 - y0) * frac),
                _ => (x0 + (x1 - x0) * frac, y0),
            }
        };
        let ang = (oy - cy).atan2(ox - cx);
        let ix = cx + ang.cos() * hole_r;
        let iy = cy + ang.sin() * hole_r;
        outer_pts.push(Vec2::new(ox, oy));
        inner_pts.push(Vec2::new(ix, iy));
    }

    for &nz in &[1.0f32, -1.0f32] {
        let z = hz * nz;
        let n = Vec3::new(0.0, 0.0, nz);
        for i in 0..total {
            let i0 = inner_pts[i];
            let i1 = inner_pts[i + 1];
            let o1 = outer_pts[i + 1];
            let o0 = outer_pts[i];
            push_quad_checked(
                &mut m.vertices,
                &mut m.indices,
                Vec3::new(i0.x, i0.y, z),
                Vec3::new(i1.x, i1.y, z),
                Vec3::new(o1.x, o1.y, z),
                Vec3::new(o0.x, o0.y, z),
                n,
                n,
                n,
                n,
                [0.0, 0.0],
                [1.0, 0.0],
                [1.0, 1.0],
                [0.0, 1.0],
            );
        }
    }

    for i in 0..total {
        let p0 = inner_pts[i];
        let p1 = inner_pts[i + 1];
        let n0 = Vec3::new(cx - p0.x, cy - p0.y, 0.0).normalize_or_zero();
        let n1 = Vec3::new(cx - p1.x, cy - p1.y, 0.0).normalize_or_zero();
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(p0.x, p0.y, -hz),
            Vec3::new(p1.x, p1.y, -hz),
            Vec3::new(p1.x, p1.y, hz),
            Vec3::new(p0.x, p0.y, hz),
            n0,
            n1,
            n1,
            n0,
            [0.0, 0.0],
            [1.0, 0.0],
            [1.0, 1.0],
            [0.0, 1.0],
        );
    }

    let corners = [
        (Vec2::new(x1, y0), Vec2::new(x1, y1), Vec3::X),
        (Vec2::new(x1, y1), Vec2::new(x0, y1), Vec3::Y),
        (Vec2::new(x0, y1), Vec2::new(x0, y0), Vec3::NEG_X),
        (Vec2::new(x0, y0), Vec2::new(x1, y0), Vec3::NEG_Y),
    ];
    for &(c0, c1, n_out) in &corners {
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(c0.x, c0.y, -hz),
            Vec3::new(c1.x, c1.y, -hz),
            Vec3::new(c1.x, c1.y, hz),
            Vec3::new(c0.x, c0.y, hz),
            n_out,
            n_out,
            n_out,
            n_out,
            [0.0, 0.0],
            [1.0, 0.0],
            [1.0, 1.0],
            [0.0, 1.0],
        );
    }

    m
}

/// Builds a continuous 3.81 mm wide magnetic tape ribbon along `(x, y)` waypoints,
/// parameterized in exact `20.0 mm` physical arc-length units for zero-slip velocity sync!
fn build_tape_ribbon(pts: &[(f32, f32)], z_half_width: f32) -> MeshData {
    let mut m = empty_mesh();
    if pts.len() < 2 {
        return m;
    }
    let mut cum_len = 0.0f32;
    for i in 0..(pts.len() - 1) {
        let p0 = Vec2::new(pts[i].0, pts[i].1);
        let p1 = Vec2::new(pts[i + 1].0, pts[i + 1].1);
        let seg = p1 - p0;
        let len = seg.length();
        if len < 1e-6 {
            continue;
        }
        let u0 = cum_len / (20.0 * MM);
        cum_len += len;
        let u1 = cum_len / (20.0 * MM);

        let dir = seg / len;
        let perp = Vec3::new(-dir.y, dir.x, 0.0);
        for &s in &[1.0f32, -1.0f32] {
            let n = perp * s;
            let eps = perp * (s * 0.04 * MM);
            let a0 = Vec3::new(p0.x, p0.y, -z_half_width) + eps;
            let a1 = Vec3::new(p1.x, p1.y, -z_half_width) + eps;
            let b1 = Vec3::new(p1.x, p1.y, z_half_width) + eps;
            let b0 = Vec3::new(p0.x, p0.y, z_half_width) + eps;
            push_quad_checked(
                &mut m.vertices,
                &mut m.indices,
                a0,
                a1,
                b1,
                b0,
                n,
                n,
                n,
                n,
                [u0, 0.0],
                [u1, 0.0],
                [u1, 1.0],
                [u0, 1.0],
            );
        }
    }
    m
}

/// Builds a flat untinted card quad `[x0..x1] x [y0..y1]` at `z`.
fn build_art_quad(x0: f32, y0: f32, x1: f32, y1: f32, z: f32, nz: f32) -> MeshData {
    let mut m = empty_mesh();
    let n = Vec3::new(0.0, 0.0, nz);
    let p0 = Vec3::new(x0, y0, z);
    let p1 = Vec3::new(x1, y0, z);
    let p2 = Vec3::new(x1, y1, z);
    let p3 = Vec3::new(x0, y1, z);
    if nz >= 0.0 {
        push_quad_checked(&mut m.vertices, &mut m.indices, p0, p1, p2, p3, n, n, n, n, [0.0, 1.0], [1.0, 1.0], [1.0, 0.0], [0.0, 0.0]);
    } else {
        push_quad_checked(&mut m.vertices, &mut m.indices, p1, p0, p3, p2, n, n, n, n, [0.0, 1.0], [1.0, 1.0], [1.0, 0.0], [0.0, 0.0]);
    }
    m
}

/// Builds a front-facing (`+Z`) rectangular cover-art panel `[x0..x1] x [y0..y1]` with a **TRUE CIRCULAR HOLLOW CUTOUT**
/// of radius `hole_r` centered at `(cx, cy)`, mapping UVs cleanly from global cover bounds `[gx0..gx1] x [gy0..gy1]`.
#[allow(clippy::too_many_arguments)]
fn build_art_rect_with_round_hole(
    x0: f32,
    y0: f32,
    x1: f32,
    y1: f32,
    cx: f32,
    cy: f32,
    hole_r: f32,
    z: f32,
    gx0: f32,
    gx1: f32,
    gy0: f32,
    gy1: f32,
    seg_per_side: usize,
) -> MeshData {
    let mut m = empty_mesh();
    let st = seg_per_side.max(10);
    let total = st * 4;
    let gw = (gx1 - gx0).max(1e-5);
    let gh = (gy1 - gy0).max(1e-5);
    // Aspect-correct center crop on a 1:1 album cover texture
    let aspect_hw = (gh / gw).min(1.0);
    let map_uv = |px: f32, py: f32| -> [f32; 2] {
        let u = ((px - gx0) / gw).clamp(0.0, 1.0);
        let v_norm = ((gy1 - py) / gh).clamp(0.0, 1.0);
        let v = 0.5 + (v_norm - 0.5) * aspect_hw;
        [u, v]
    };

    let mut outer_pts = Vec::with_capacity(total + 1);
    let mut inner_pts = Vec::with_capacity(total + 1);
    for i in 0..=total {
        let side = (i / st).min(3);
        let frac = if i == total { 0.0 } else { (i % st) as f32 / st as f32 };
        let (ox, oy) = if i == total {
            (x1, y0)
        } else {
            match side {
                0 => (x1, y0 + (y1 - y0) * frac),
                1 => (x1 - (x1 - x0) * frac, y1),
                2 => (x0, y1 - (y1 - y0) * frac),
                _ => (x0 + (x1 - x0) * frac, y0),
            }
        };
        let ang = (oy - cy).atan2(ox - cx);
        let ix = cx + ang.cos() * hole_r;
        let iy = cy + ang.sin() * hole_r;
        outer_pts.push(Vec2::new(ox, oy));
        inner_pts.push(Vec2::new(ix, iy));
    }

    let n = Vec3::Z;
    for i in 0..total {
        let i0 = inner_pts[i];
        let i1 = inner_pts[i + 1];
        let o1 = outer_pts[i + 1];
        let o0 = outer_pts[i];
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(i0.x, i0.y, z),
            Vec3::new(i1.x, i1.y, z),
            Vec3::new(o1.x, o1.y, z),
            Vec3::new(o0.x, o0.y, z),
            n,
            n,
            n,
            n,
            map_uv(i0.x, i0.y),
            map_uv(i1.x, i1.y),
            map_uv(o1.x, o1.y),
            map_uv(o0.x, o0.y),
        );
    }
    m
}

/// Builds a precision machined toothed metallic idler gear centered at `(0,0,0)`.
fn build_toothed_gear(pitch_r: f32, bore_r: f32, thickness: f32, teeth: u16) -> MeshData {
    let mut m = empty_mesh();
    let root_r = pitch_r * 0.86;
    let tip_r = pitch_r * 1.08;
    // Main gear body + raised hub boss
    append_mesh(&mut m, &build_xy_disc(bore_r, root_r, thickness, 36), Mat4::IDENTITY);
    append_mesh(&mut m, &build_xy_disc(bore_r, bore_r * 1.65, thickness * 1.25, 24), Mat4::IDENTITY);

    let tooth_h = tip_r - root_r + 0.15 * MM;
    let tooth_w = (TAU * pitch_r / (teeth as f32 * 2.25)).max(0.35 * MM);
    let tooth_mesh = build_chamfer_box(tooth_w, tooth_h, thickness * 0.92, 0.08 * MM);
    let r_mid = (root_r + tip_r) * 0.5;
    for k in 0..teeth {
        let ang = (k as f32 / teeth as f32) * TAU;
        let (sa, ca) = ang.sin_cos();
        let xf = Mat4::from_translation(Vec3::new(ca * r_mid, sa * r_mid, 0.0))
            * Mat4::from_rotation_z(ang - FRAC_PI_2);
        append_mesh(&mut m, &tooth_mesh, xf);
    }
    m
}

/// Analytical outward normal angle `phi` of the exact external common tangent between circle `(c1, r1)` and `(c2, r2)`.
/// Guarantees the straight tape segment leaves `c1` at exact tangent `c1 + r1*(cos phi, sin phi)` and arrives at `c2`
/// at exact tangent `c2 + r2*(cos phi, sin phi)` with ZERO secant interpenetration!
fn circle_outer_tangent_angle(c1: Vec2, r1: f32, c2: Vec2, r2: f32, sign: f32) -> f32 {
    let d = c2 - c1;
    let dist = d.length().max(1e-4);
    let alpha = d.y.atan2(d.x);
    let cos_beta = ((r1 - r2) / dist).clamp(-0.999, 0.999);
    alpha + sign * cos_beta.acos()
}

/// Builds a sharp, coplanar axis-aligned box `[x0..x1] x [y0..y1] x [z0..z1]` with zero internal seam chamfers,
/// allowing adjacent faceplate tiles to merge into a single 100% seamless machined metallic plane.
fn build_coplanar_box(x0: f32, y0: f32, z0: f32, x1: f32, y1: f32, z1: f32) -> MeshData {
    let mut m = empty_mesh();
    // +Z front
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(x0, y0, z1),
        Vec3::new(x1, y0, z1),
        Vec3::new(x1, y1, z1),
        Vec3::new(x0, y1, z1),
        Vec3::Z,
        Vec3::Z,
        Vec3::Z,
        Vec3::Z,
        [0.0, 1.0],
        [1.0, 1.0],
        [1.0, 0.0],
        [0.0, 0.0],
    );
    // -Z back
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(x1, y0, z0),
        Vec3::new(x0, y0, z0),
        Vec3::new(x0, y1, z0),
        Vec3::new(x1, y1, z0),
        Vec3::NEG_Z,
        Vec3::NEG_Z,
        Vec3::NEG_Z,
        Vec3::NEG_Z,
        [0.0, 1.0],
        [1.0, 1.0],
        [1.0, 0.0],
        [0.0, 0.0],
    );
    // +X right
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(x1, y0, z1),
        Vec3::new(x1, y0, z0),
        Vec3::new(x1, y1, z0),
        Vec3::new(x1, y1, z1),
        Vec3::X,
        Vec3::X,
        Vec3::X,
        Vec3::X,
        [0.0, 1.0],
        [1.0, 1.0],
        [1.0, 0.0],
        [0.0, 0.0],
    );
    // -X left
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(x0, y0, z0),
        Vec3::new(x0, y0, z1),
        Vec3::new(x0, y1, z1),
        Vec3::new(x0, y1, z0),
        Vec3::NEG_X,
        Vec3::NEG_X,
        Vec3::NEG_X,
        Vec3::NEG_X,
        [0.0, 1.0],
        [1.0, 1.0],
        [1.0, 0.0],
        [0.0, 0.0],
    );
    // +Y top
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(x0, y1, z1),
        Vec3::new(x1, y1, z1),
        Vec3::new(x1, y1, z0),
        Vec3::new(x0, y1, z0),
        Vec3::Y,
        Vec3::Y,
        Vec3::Y,
        Vec3::Y,
        [0.0, 1.0],
        [1.0, 1.0],
        [1.0, 0.0],
        [0.0, 0.0],
    );
    // -Y bottom
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(x0, y0, z0),
        Vec3::new(x1, y0, z0),
        Vec3::new(x1, y0, z1),
        Vec3::new(x0, y0, z1),
        Vec3::NEG_Y,
        Vec3::NEG_Y,
        Vec3::NEG_Y,
        Vec3::NEG_Y,
        [0.0, 1.0],
        [1.0, 1.0],
        [1.0, 0.0],
        [0.0, 0.0],
    );
    m
}

/// Builds an **Opaque Anodized Metallic Shell Half** (`is_front = true` -> `+Z`, `false` -> `-Z`)
/// - Front (`+Z`):
///   1) 100% Unified Coplanar Outer Plane (`Z = +4.50 mm`) across top, sides, center pillar & bottom (ZERO horizontal top seam or trapezoid step!),
///   2) Two `0.32 mm` recessed `38.0 x 38.0 mm` cover pockets (`Z_floor = +4.16 mm`), each with ONLY a tight `R = 5.55 mm` center spline bore,
///   3) Solid lower-left & lower-right corners (deleted outer alignment holes) and 100% SOLID sealed backing behind the lower-center grille!
/// - Rear (`-Z`): Clean flush solid metallic backing plate supporting the expanded `95.6 x 59.6 mm` back album cover!
fn build_flush_crystal_shell_half(is_front: bool) -> MeshData {
    let mut m = empty_mesh();
    let sign = if is_front { 1.0f32 } else { -1.0f32 };
    let wall = 1.10 * MM;
    let z_face = sign * (4.50 * MM - wall * 0.5);
    let z_mid = sign * 2.25 * MM;

    if is_front {
        let z_in = 3.45 * MM;
        let z_out = 4.50 * MM;
        let z_pocket = 4.16 * MM;

        // 1. Unified Coplanar `+4.50 mm` Front Metallic Frame (zero chamfer seams between coplanar tiles!)
        // Top full-width band (`y ∈ [+21.20..+31.90]`)
        append_mesh(&mut m, &build_coplanar_box(-50.20 * MM, 21.20 * MM, z_in, 50.20 * MM, 31.90 * MM, z_out), Mat4::IDENTITY);
        // Left border (`x ∈ [-50.20..-40.25]`), Center divider (`x ∈ [-2.25..+2.25]`), Right border (`x ∈ [+40.25..+50.20]`)
        append_mesh(&mut m, &build_coplanar_box(-50.20 * MM, -16.80 * MM, z_in, -40.25 * MM, 21.20 * MM, z_out), Mat4::IDENTITY);
        append_mesh(&mut m, &build_coplanar_box(-2.25 * MM, -16.80 * MM, z_in, 2.25 * MM, 21.20 * MM, z_out), Mat4::IDENTITY);
        append_mesh(&mut m, &build_coplanar_box(40.25 * MM, -16.80 * MM, z_in, 50.20 * MM, 21.20 * MM, z_out), Mat4::IDENTITY);

        // 2. Two Recessed `38.0 x 38.0 mm` Cover Pocket Backing Plates (`z ∈ [3.45..4.16 mm]`, tight `R = 5.55 mm` center bore only!)
        let pocket_thick = z_pocket - z_in;
        let z_pocket_mid = (z_in + z_pocket) * 0.5;
        append_mesh(
            &mut m,
            &build_rect_with_round_hole(-40.25 * MM, -16.80 * MM, -2.25 * MM, 21.20 * MM, -21.25 * MM, 2.20 * MM, 5.55 * MM, pocket_thick, 14),
            Mat4::from_translation(Vec3::new(0.0, 0.0, z_pocket_mid)),
        );
        append_mesh(
            &mut m,
            &build_rect_with_round_hole(2.25 * MM, -16.80 * MM, 40.25 * MM, 21.20 * MM, 21.25 * MM, 2.20 * MM, 5.55 * MM, pocket_thick, 14),
            Mat4::from_translation(Vec3::new(0.0, 0.0, z_pocket_mid)),
        );

        // 3. Coplanar `+4.50 mm` Lower Band (`y ∈ [-31.90..-16.80]`):
        //    - Solid outer corners (`|x| ∈ [30.00..50.20]` — NO outer alignment holes!)
        //    - Two capstan bores at `(±23.80, -24.20, R = 1.70 mm)`
        //    - 100% SOLID sealed center panel (`x ∈ [-17.60..+17.60]` — NO hole behind counter grille when closed!)
        append_mesh(&mut m, &build_coplanar_box(-50.20 * MM, -31.90 * MM, z_in, -30.00 * MM, -16.80 * MM, z_out), Mat4::IDENTITY);
        append_mesh(&mut m, &build_coplanar_box(30.00 * MM, -31.90 * MM, z_in, 50.20 * MM, -16.80 * MM, z_out), Mat4::IDENTITY);
        append_mesh(&mut m, &build_coplanar_box(-17.60 * MM, -31.90 * MM, z_in, 17.60 * MM, -16.80 * MM, z_out), Mat4::IDENTITY);

        let low_thick = z_out - z_in;
        let z_low_mid = (z_in + z_out) * 0.5;
        append_mesh(
            &mut m,
            &build_rect_with_round_hole(-30.00 * MM, -31.90 * MM, -17.60 * MM, -16.80 * MM, -23.80 * MM, -24.20 * MM, 1.70 * MM, low_thick, 10),
            Mat4::from_translation(Vec3::new(0.0, 0.0, z_low_mid)),
        );
        append_mesh(
            &mut m,
            &build_rect_with_round_hole(17.60 * MM, -31.90 * MM, 30.00 * MM, -16.80 * MM, 23.80 * MM, -24.20 * MM, 1.70 * MM, low_thick, 10),
            Mat4::from_translation(Vec3::new(0.0, 0.0, z_low_mid)),
        );
    } else {
        // Rear (`-Z`) Clean Solid Opaque Metallic Backing Plate (`100.4 x 63.8 mm`)
        // Supports the expanded `95.6 x 59.6 mm` back album cover flush with a sleek metallic bezel!
        append_mesh(
            &mut m,
            &build_chamfer_box(100.4 * MM, 63.8 * MM, wall, 0.28 * MM),
            Mat4::from_translation(Vec3::new(0.0, 0.0, z_face)),
        );
    }

    // 4 Outer-Wall-Only Bottom Chamber Bridge Tabs (`|z| ∈ [2.35..4.45 mm]` — leaving `z ∈ [-2.35..+2.35 mm]` WIDE OPEN for the `±1.905 mm` tape!)
    for &px in &[-31.6 * MM, -10.6 * MM, 10.6 * MM, 31.6 * MM] {
        append_mesh(
            &mut m,
            &build_chamfer_box(1.5 * MM, 6.2 * MM, 2.05 * MM, 0.22 * MM),
            Mat4::from_translation(Vec3::new(px, -28.8 * MM, sign * 3.40 * MM)),
        );
    }

    // Smooth Continuous Perimeter Side Walls (recessed 0.05 mm inside ±4.50 mm so front face stays 100% flush!)
    let side_z_span = 4.40 * MM;
    append_mesh(
        &mut m,
        &build_coplanar_box(-50.20 * MM, 30.30 * MM, z_mid - side_z_span * 0.5, 50.20 * MM, 31.90 * MM, z_mid + side_z_span * 0.5),
        Mat4::IDENTITY,
    );
    for &sx in &[-1.0f32, 1.0f32] {
        let (x_l, x_r) = if sx < 0.0 { (-50.20 * MM, -48.60 * MM) } else { (48.60 * MM, 50.20 * MM) };
        append_mesh(
            &mut m,
            &build_coplanar_box(x_l, -31.90 * MM, z_mid - side_z_span * 0.5, x_r, 31.90 * MM, z_mid + side_z_span * 0.5),
            Mat4::IDENTITY,
        );
        let (bx_l, bx_r) = if sx < 0.0 { (-50.20 * MM, -34.00 * MM) } else { (34.00 * MM, 50.20 * MM) };
        append_mesh(
            &mut m,
            &build_coplanar_box(bx_l, -31.90 * MM, z_mid - side_z_span * 0.5, bx_r, -30.30 * MM, z_mid + side_z_span * 0.5),
            Mat4::IDENTITY,
        );
    }

    m
}

/// Builds a 3-Spoke Open-Reel Anodized Metallic Flange (`Ø 35.8 mm`, inner clearance `±2.00 mm` around `±1.905 mm` tape!).
fn build_open_reel_flange() -> MeshData {
    let mut m = empty_mesh();
    let r_hub_in = 10.0 * MM;
    let r_hub_out = 11.4 * MM;
    let r_rim_in = 16.2 * MM;
    let r_rim_out = 17.9 * MM;
    let plate_t = 0.50 * MM;

    // Centered at `±2.25 mm` -> inner faces at `±2.00 mm`, cleanly clearing the `±1.905 mm` tape!
    for &z_plate in &[-2.25 * MM, 2.25 * MM] {
        let xf = Mat4::from_translation(Vec3::new(0.0, 0.0, z_plate));
        append_mesh(&mut m, &build_xy_disc(r_rim_in, r_rim_out, plate_t, 56), xf);
        append_mesh(&mut m, &build_xy_disc(r_hub_in, r_hub_out, plate_t, 44), xf);

        for k in 0..3 {
            let base_deg = 30.0 + (k as f32) * 120.0;
            for &offset_deg in &[-10.5f32, 10.5f32] {
                let a0 = (base_deg + offset_deg - 4.8).to_radians();
                let a1 = (base_deg + offset_deg + 4.8).to_radians();
                append_mesh(&mut m, &build_xy_sector(r_hub_out - 0.12 * MM, r_rim_in + 0.12 * MM, plate_t, a0, a1, 4), xf);
            }
            let c0 = (base_deg - 10.5).to_radians();
            let c1 = (base_deg + 10.5).to_radians();
            append_mesh(&mut m, &build_xy_sector(13.3 * MM, 14.3 * MM, plate_t, c0, c1, 4), xf);
        }
    }
    m
}

/// Builds a 100% Smooth-Outer-Barrel Hub (`R_out = 10.0 mm`) + 6 Inward Bore Splines (`R_bore = 5.5 mm`).
fn build_smooth_hub_and_clamp() -> (MeshData, MeshData) {
    let mut hub = empty_mesh();
    let mut clamp = empty_mesh();

    append_mesh(&mut hub, &build_xy_disc(5.5 * MM, 10.0 * MM, 4.8 * MM, 56), Mat4::IDENTITY);
    append_mesh(&mut hub, &build_xy_disc(5.5 * MM, 7.5 * MM, 6.2 * MM, 44), Mat4::IDENTITY);

    let tooth = build_chamfer_box(1.35 * MM, 1.80 * MM, 6.2 * MM, 0.18 * MM);
    for k in 0..6 {
        let ang = (k as f32) * (TAU / 6.0);
        let (sa, ca) = ang.sin_cos();
        let r_c = 4.78 * MM;
        let xf = Mat4::from_translation(Vec3::new(ca * r_c, sa * r_c, 0.0))
            * Mat4::from_rotation_z(ang + FRAC_PI_2);
        append_mesh(&mut hub, &tooth, xf);
    }

    append_mesh(
        &mut clamp,
        &build_xy_sector(8.2 * MM, 9.85 * MM, 5.0 * MM, -0.70, 0.70, 12),
        Mat4::IDENTITY,
    );

    (hub, clamp)
}

/// Builds a Physically Rigorous **Smooth-Barrel Flanged Corner Guide Roller** (`R_barrel = 3.30 mm`):
/// - Outer tape-bearing barrel (`R = 3.30 mm`) is a 100% continuous smooth cylinder!
/// - Smooth flanges (`R = 3.68 mm`) sit at `z = ±2.10 mm` (`inner face = ±1.92 mm`, cradling the `±1.905 mm` tape without touching!).
fn build_smooth_flanged_roller() -> MeshData {
    let mut m = empty_mesh();
    append_mesh(&mut m, &build_xy_disc(2.75 * MM, GUIDE_ROLLER_RADIUS_MM * MM, 3.82 * MM, 36), Mat4::IDENTITY);
    for &zf in &[-2.10 * MM, 2.10 * MM] {
        append_mesh(
            &mut m,
            &build_xy_disc(2.75 * MM, 3.68 * MM, 0.36 * MM, 36),
            Mat4::from_translation(Vec3::new(0.0, 0.0, zf)),
        );
    }
    append_mesh(&mut m, &build_xy_disc(1.10 * MM, 1.75 * MM, 3.5 * MM, 24), Mat4::IDENTITY);
    for k in 0..3 {
        let a0 = (k as f32) * (TAU / 3.0);
        append_mesh(&mut m, &build_xy_sector(1.70 * MM, 2.80 * MM, 2.4 * MM, a0, a0 + 0.68, 4), Mat4::IDENTITY);
    }
    m
}

pub fn build_complete_cassette() -> CassetteMeshes {
    let mut internal_skeleton = empty_mesh();
    let mut internal_fasteners = empty_mesh();
    let mut internal_dark = empty_mesh();
    let mut internal_pins_chrome = empty_mesh();
    let mut copper_brass = empty_mesh();
    let mut pressure_pad_felt = empty_mesh();

    // =========================================================================
    // 1. ALL-INTERNAL SKELETON & HARMONIZED FASTENING PILLARS (ZERO COLLISIONS!)
    // =========================================================================
    append_mesh(
        &mut internal_skeleton,
        &build_chamfer_box(86.0 * MM, 1.4 * MM, 3.6 * MM, 0.25 * MM),
        Mat4::from_translation(Vec3::new(0.0, 29.6 * MM, 0.0)),
    );
    for &sx in &[-1.0f32, 1.0f32] {
        // Side internal ribs kept strictly in upper zone (`y ∈ [-15.0..+27.5]`) at `x = ±47.3 mm` -> `3.4 mm` clear of tape!
        append_mesh(
            &mut internal_skeleton,
            &build_chamfer_box(1.4 * MM, 42.5 * MM, 3.6 * MM, 0.25 * MM),
            Mat4::from_translation(Vec3::new(sx * 47.3 * MM, 6.25 * MM, 0.0)),
        );
        append_mesh(
            &mut internal_skeleton,
            &build_chamfer_box(4.2 * MM, 1.8 * MM, 3.5 * MM, 0.25 * MM),
            Mat4::from_translation(Vec3::new(sx * 39.5 * MM, 30.2 * MM, 0.0)),
        );
        // Upper-only dust-guard arc (`68° .. 112°` strictly at top of spools!)
        append_mesh(
            &mut internal_skeleton,
            &build_xy_sector(19.0 * MM, 19.6 * MM, 3.2 * MM, 68.0_f32.to_radians(), 112.0_f32.to_radians(), 12),
            Mat4::from_translation(Vec3::new(sx * 21.25 * MM, 2.20 * MM, 0.0)),
        );
        // Hollow Capstan Sleeves (`±23.80, -24.20`, kept strictly inside `z ∈ [-4.1..+4.1 mm]` flush shell!)
        append_mesh(
            &mut internal_fasteners,
            &build_xy_disc(1.70 * MM, 2.20 * MM, 8.2 * MM, 22),
            Mat4::from_translation(Vec3::new(sx * 23.80 * MM, -24.20 * MM, 0.0)),
        );
    }

    // 4 Internal Corner Dowel Pillars (`(±47.2, ±28.8)`) + 1 Trapezoid Dowel (`(0, -20.2)`), strictly inside `z ∈ [-3.5..+3.5 mm]`!
    for &(px, py) in &[
        (-47.20 * MM, 28.80 * MM),
        (47.20 * MM, 28.80 * MM),
        (-47.20 * MM, -28.80 * MM),
        (47.20 * MM, -28.80 * MM),
        (0.0 * MM, -20.20 * MM),
    ] {
        append_mesh(
            &mut internal_fasteners,
            &build_xy_disc(0.55 * MM, 1.45 * MM, 7.0 * MM, 22),
            Mat4::from_translation(Vec3::new(px, py, 0.0)),
        );
    }

    // =========================================================================
    // 2. INTERNAL SHIELD, COPPER SPRING, FELT PAD & SMOOTH TANGENT GUIDE PINS
    // =========================================================================
    append_mesh(
        &mut internal_dark,
        &build_chamfer_box(10.2 * MM, 2.4 * MM, 3.6 * MM, 0.25 * MM),
        Mat4::from_translation(Vec3::new(0.0, -26.10 * MM, 0.0)),
    );
    append_mesh(
        &mut copper_brass,
        &build_chamfer_box(15.6 * MM, 0.38 * MM, 3.4 * MM, 0.08 * MM),
        Mat4::from_translation(Vec3::new(0.0, -27.70 * MM, 0.0)),
    );
    // Felt pad (`4.4 x 1.8 mm`) centered at `-28.80 mm` -> bottom face `-29.70 mm` kisses `+Y` back of tape (`-29.80 mm`)!
    append_mesh(
        &mut pressure_pad_felt,
        &build_chamfer_box(4.4 * MM, 1.80 * MM, 3.6 * MM, 0.25 * MM),
        Mat4::from_translation(Vec3::new(0.0, -28.80 * MM, 0.0)),
    );

    for &roller_c in &[CASSETTE_LEFT_ROLLER, CASSETTE_RIGHT_ROLLER] {
        append_mesh(&mut internal_pins_chrome, &build_xy_disc(0.0, 1.08 * MM, 7.0 * MM, 16), Mat4::from_translation(roller_c));
        append_mesh(&mut copper_brass, &build_xy_disc(1.08 * MM, 1.72 * MM, 3.9 * MM, 20), Mat4::from_translation(roller_c));
    }

    // Chrome axles & brass bushings for the 3 internal idler gears
    for &idler_c in &[CASSETTE_LEFT_IDLER, CASSETTE_RIGHT_IDLER, CASSETTE_CENTER_IDLER] {
        append_mesh(&mut internal_pins_chrome, &build_xy_disc(0.0, 0.95 * MM, 6.4 * MM, 16), Mat4::from_translation(idler_c));
        append_mesh(&mut copper_brass, &build_xy_disc(0.95 * MM, 1.50 * MM, 3.8 * MM, 18), Mat4::from_translation(idler_c));
    }

    // 4 Smooth Cylindrical Tape-Guide Pins (`R = 0.80 mm`): tape wraps around their OUTER `-Y` bottom faces!
    let pin_outer_l = Vec2::new(-34.00, -28.25);
    let pin_inner_l = Vec2::new(-14.60, -28.95);
    let pin_inner_r = Vec2::new(14.60, -28.95);
    let pin_outer_r = Vec2::new(34.00, -28.25);
    for &p in &[pin_outer_l, pin_inner_l, pin_inner_r, pin_outer_r] {
        append_mesh(
            &mut internal_pins_chrome,
            &build_xy_disc(0.0, 0.80 * MM, 5.4 * MM, 16),
            Mat4::from_translation(Vec3::new(p.x * MM, p.y * MM, 0.0)),
        );
    }

    // =========================================================================
    // 3. ANALYTICAL TANGENT & CIRCULAR-ARC 3.81 mm MAGNETIC TAPE PATH (ZERO COLLISIONS!)
    // =========================================================================
    let tape_pack_left = build_xy_disc(10.0 * MM, REEL_LEFT_PACK_RADIUS_MM * MM, 3.81 * MM, 64);
    let tape_pack_right = build_xy_disc(10.0 * MM, REEL_RIGHT_PACK_RADIUS_MM * MM, 3.81 * MM, 64);

    let c_spool_l = Vec2::new(-21.25, 2.20);
    let c_roll_l = Vec2::new(-41.60, -24.80);
    let c_roll_r = Vec2::new(41.60, -24.80);
    let c_spool_r = Vec2::new(21.25, 2.20);
    let r_roll_wrap = GUIDE_ROLLER_RADIUS_MM + 0.10; // 3.40 mm (rides cleanly outside `3.30 mm` smooth barrel!)
    let r_pin_wrap = 0.90; // rides cleanly outside `0.80 mm` guide pins!

    // Exact outer-left tangent normal angle from Left Spool (`R = 17.50`) to Left Roller (`R = 3.40`)
    let phi_l = circle_outer_tangent_angle(c_spool_l, REEL_LEFT_PACK_RADIUS_MM, c_roll_l, r_roll_wrap, -1.0);
    // Exact outer-right tangent normal angle from Right Roller (`R = 3.40`) to Right Spool (`R = 13.90`)
    let phi_r = circle_outer_tangent_angle(c_spool_r, REEL_RIGHT_PACK_RADIUS_MM, c_roll_r, r_roll_wrap, 1.0);

    let mut ribbon_mm: Vec<Vec2> = Vec::with_capacity(56);

    // 1) Exact tangent exit off Left Spool
    ribbon_mm.push(c_spool_l + Vec2::new(phi_l.cos(), phi_l.sin()) * REEL_LEFT_PACK_RADIUS_MM);

    // 2) 16-segment smooth circular arc around Left Smooth Guide Roller (`phi_l` -> `262°`)
    let end_l = 262.0_f32.to_radians();
    let start_l = if phi_l < 0.0 { phi_l + TAU } else { phi_l };
    for s in 0..=16 {
        let a = start_l + (end_l - start_l) * (s as f32 / 16.0);
        ribbon_mm.push(c_roll_l + Vec2::new(a.cos(), a.sin()) * r_roll_wrap);
    }

    // 3) Smooth 3-point tangent wrap under Left Outer Guide Pin `(-34.00, -28.25)`
    for &deg in &[252.0f32, 266.0, 276.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_outer_l + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }

    // 4) Smooth 3-point tangent wrap under Left Inner Head Pin `(-14.60, -28.95)`
    for &deg in &[262.0f32, 268.0, 270.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_inner_l + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }

    // 5) Straight taut span across the Center Magnetic Head Mouth (`y = -29.85 mm`, right in front of Felt Pad!)
    ribbon_mm.push(Vec2::new(0.0, -29.85));

    // 6) Smooth 3-point tangent wrap under Right Inner Head Pin `(+14.60, -28.95)`
    for &deg in &[270.0f32, 272.0, 278.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_inner_r + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }

    // 7) Smooth 3-point tangent wrap under Right Outer Guide Pin `(+34.00, -28.25)`
    for &deg in &[264.0f32, 274.0, 288.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_outer_r + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }

    // 8) 16-segment smooth circular arc around Right Smooth Guide Roller (`-82°` -> `phi_r`)
    let start_r = -82.0_f32.to_radians();
    for s in 0..=16 {
        let a = start_r + (phi_r - start_r) * (s as f32 / 16.0);
        ribbon_mm.push(c_roll_r + Vec2::new(a.cos(), a.sin()) * r_roll_wrap);
    }

    // 9) Exact tangent entry onto Right Spool
    ribbon_mm.push(c_spool_r + Vec2::new(phi_r.cos(), phi_r.sin()) * REEL_RIGHT_PACK_RADIUS_MM);

    let ribbon_pts: Vec<(f32, f32)> = ribbon_mm.iter().map(|p| (p.x * MM, p.y * MM)).collect();
    let tape_ribbon_path = build_tape_ribbon(&ribbon_pts, 1.905 * MM);

    // =========================================================================
    // 4. COPLANAR METALLIC SHELLS, DUAL RECESSED FULL 1:1 COVERS, CREAM ACCENTS & EXPANDED BACK COVER
    // =========================================================================
    let shell_front_crystal = build_flush_crystal_shell_half(true);
    let shell_rear_crystal = build_flush_crystal_shell_half(false);

    // Side-A (`+Z`) Two Full Uncropped 1:1 Square Covers (`38.0 x 38.0 mm`), recessed `0.32 mm` at `z = +4.18 mm`:
    // - Left full 1:1 cover: `x ∈ [-40.25..-2.25], y ∈ [-16.80..+21.20]` (independent `UV ∈ [0..1] x [0..1]`)
    // - Right full 1:1 cover: `x ∈ [+2.25..+40.25], y ∈ [-16.80..+21.20]` (independent `UV ∈ [0..1] x [0..1]`)
    // - Tight `R = 5.55 mm` center hole ONLY (exposing only the 6 spinning hub teeth; all outer area is 100% cover!)
    let mut cover_square_front = empty_mesh();
    let front_cov_z = 4.18 * MM;
    let cy0 = -16.80 * MM;
    let cy1 = 21.20 * MM;
    append_mesh(
        &mut cover_square_front,
        &build_art_rect_with_round_hole(
            -40.25 * MM,
            cy0,
            -2.25 * MM,
            cy1,
            -21.25 * MM,
            2.20 * MM,
            5.55 * MM,
            front_cov_z,
            -40.25 * MM,
            -2.25 * MM,
            cy0,
            cy1,
            16,
        ),
        Mat4::IDENTITY,
    );
    append_mesh(
        &mut cover_square_front,
        &build_art_rect_with_round_hole(
            2.25 * MM,
            cy0,
            40.25 * MM,
            cy1,
            21.25 * MM,
            2.20 * MM,
            5.55 * MM,
            front_cov_z,
            2.25 * MM,
            40.25 * MM,
            cy0,
            cy1,
            16,
        ),
        Mat4::IDENTITY,
    );

    // Side-B (`-Z`) Expanded Ultra-HD SDF-Masked Center-Cropped Cover (`95.6 x 59.6 mm` at `x ∈ [-47.8..+47.8], y ∈ [-29.8..+29.8]`)
    // Flush on the rear metallic face (`z = -4.58 mm`), filling almost the entire back of the cassette!
    let back_masked_cover = build_art_quad(-47.8 * MM, -29.8 * MM, 47.8 * MM, 29.8 * MM, -4.58 * MM, -1.0);

    // Fixed Creamy-White (`#F5F0E6`) Structural Accents:
    // 1) ONE single creamy-white center bore ring (`R = 5.52..6.55 mm`) per cover
    // 2) Lower-middle 2 creamy-white capstan rings (`±23.80, -24.20`)
    // 3) Lower-middle creamy-white rectangular counter grille frame + 8 vertical bars on sealed `+4.50 mm` face
    let mut cream_accents = empty_mesh();
    for &sx in &[-1.0f32, 1.0f32] {
        append_mesh(
            &mut cream_accents,
            &build_xy_disc(5.52 * MM, 6.55 * MM, 0.36 * MM, 48),
            Mat4::from_translation(Vec3::new(sx * 21.25 * MM, 2.20 * MM, 4.35 * MM)),
        );
        append_mesh(
            &mut cream_accents,
            &build_xy_disc(1.70 * MM, 2.85 * MM, 0.38 * MM, 32),
            Mat4::from_translation(Vec3::new(sx * 23.80 * MM, -24.20 * MM, 4.68 * MM)),
        );
    }
    let grille_z = 4.67 * MM;
    append_mesh(
        &mut cream_accents,
        &build_chamfer_box(31.2 * MM, 0.75 * MM, 0.36 * MM, 0.08 * MM),
        Mat4::from_translation(Vec3::new(0.0, -21.3 * MM, grille_z)),
    );
    append_mesh(
        &mut cream_accents,
        &build_chamfer_box(31.2 * MM, 0.75 * MM, 0.36 * MM, 0.08 * MM),
        Mat4::from_translation(Vec3::new(0.0, -27.1 * MM, grille_z)),
    );
    for &sx in &[-1.0f32, 1.0f32] {
        append_mesh(
            &mut cream_accents,
            &build_chamfer_box(0.80 * MM, 6.5 * MM, 0.36 * MM, 0.08 * MM),
            Mat4::from_translation(Vec3::new(sx * 15.2 * MM, -24.2 * MM, grille_z)),
        );
    }
    for k in 0..8 {
        let bx = -12.6 + (k as f32) * 3.6;
        let bar_w = if k >= 5 { 1.35 * MM } else { 1.85 * MM };
        append_mesh(
            &mut cream_accents,
            &build_chamfer_box(bar_w, 4.1 * MM, 0.34 * MM, 0.07 * MM),
            Mat4::from_translation(Vec3::new(bx * MM, -24.2 * MM, grille_z)),
        );
    }

    // =========================================================================
    // 5. SPINNING FLANGES, SMOOTH-BARREL 6-SPLINE HUBS, GUIDE ROLLERS & IDLER GEARS
    // =========================================================================
    let reel_metallic_flange = build_open_reel_flange();
    let (reel_splined_hub, reel_clamp_accent) = build_smooth_hub_and_clamp();
    let guide_roller = build_smooth_flanged_roller();
    let idler_gear_side = build_toothed_gear(SIDE_IDLER_RADIUS_MM * MM, 1.50 * MM, 3.4 * MM, 14);
    let idler_gear_center = build_toothed_gear(CENTER_IDLER_RADIUS_MM * MM, 1.50 * MM, 3.4 * MM, 12);

    CassetteMeshes {
        internal_skeleton,
        internal_fasteners,
        internal_dark,
        internal_pins_chrome,
        copper_brass,
        pressure_pad_felt,
        tape_ribbon_path,
        shell_rear_crystal,
        shell_front_crystal,
        cream_accents,
        cover_square_front,
        back_masked_cover,
        reel_metallic_flange,
        reel_splined_hub,
        reel_clamp_accent,
        tape_pack_left,
        tape_pack_right,
        guide_roller,
        idler_gear_side,
        idler_gear_center,
    }
}
