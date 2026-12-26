use super::geometry::{MeshData, MeshVertex};
use glam::{Mat3, Mat4, Vec2, Vec3};
use std::f32::consts::{FRAC_PI_2, PI, TAU};

/// Exact 1:1 IEC 60094-1 Compact Cassette physical metric scale:
/// 1 mm = 0.0164 scene units (100.4 mm = 1.6466 units, 63.8 mm = 1.0463 units, 9.0 / 10.2 mm thickness).
/// Upright coordinate space: XY plane facing +Z (Side A front = +Z, Side B rear = -Z, +Y top, -Y sealed bottom).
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
pub const CASSETTE_LEFT_ROLLER: Vec3 = Vec3::new(-41.60 * MM, -24.80 * MM, 0.0);
pub const CASSETTE_RIGHT_ROLLER: Vec3 = Vec3::new(41.60 * MM, -24.80 * MM, 0.0);

/// Internal Secondary Idler Gears (meshed between reels, guide rollers & center tensioner)
pub const CASSETTE_LEFT_IDLER: Vec3 = Vec3::new(-35.20 * MM, -14.20 * MM, 0.0);
pub const CASSETTE_RIGHT_IDLER: Vec3 = Vec3::new(35.20 * MM, -14.20 * MM, 0.0);
pub const CASSETTE_CENTER_IDLER: Vec3 = Vec3::new(0.0 * MM, -11.80 * MM, 0.0);

/// High-Craft IEC-60094-1 Sealed Audiophile Compact Cassette Meshes:
/// - **100% Sealed Perimeter**: Rounded outer silhouette (`R = 2.40 mm`), 45° outer chamfers,
///   360° parting-line groove, tactile side grip knurling, and completely sealed bottom wall.
/// - **Preserved Twin Front 1:1 Covers**: Exact `38.0 x 38.0 mm` recessed pockets (`±2.25..±40.25`, `-16.80..+21.20`)
///   with 45° picture-frame inner bevels and compact `R = 3.85 mm` spindle bores (~54% smaller visual occlusion).
/// - **Multi-Layered Precision Exterior**: Raised bottom trapezoid bulkhead, 4 symmetric blind guide/capstan bores,
///   recessed 5-tick graduated tape-index nameplate, 5 countersunk Phillips screws, and top Side-A header channel.
pub struct CassetteMeshes {
    /// Internal CNC perimeter skeleton, upper dust-guard arcs & internal guides
    pub internal_skeleton: MeshData,
    /// Internal recessed corner dowel pillars & hollow capstan/alignment sleeves
    pub internal_fasteners: MeshData,
    /// Internal dark mu-metal magnetic shield core
    pub internal_dark: MeshData,
    /// Internal stainless roller axles & 4 smooth cylindrical tape-guide pins
    pub internal_pins_chrome: MeshData,
    /// Slim beryllium-copper pressure-pad leaf spring & machined brass roller bushings
    pub copper_brass: MeshData,
    /// Compact velvet felt pressure pad resting flush against the `+Y` back face of the tape
    pub pressure_pad_felt: MeshData,
    /// Mathematically collision-free `3.81 mm` ferric-cobalt magnetic tape ribbon
    pub tape_ribbon_path: MeshData,

    /// Rear sealed rounded-corner shell half (`-Z`) with 45° outer bevel & side grip ribs
    pub shell_rear_crystal: MeshData,
    /// Front sealed rounded-corner shell half (`+Z`) with raised trapezoid bulkhead, cover bevels, header channel & grip ribs
    pub shell_front_crystal: MeshData,
    /// Contrast-protected metallic/satin exterior trim (slim reel bezels, 4 trapezoid bore collars, nameplate bezel & 5-tick scale, header `A` & `◀` relief)
    pub cream_accents: MeshData,
    /// Deep matte-obsidian exterior recesses on front shell (screw wells, Phillips `+` slots, 4 blind bore floors, nameplate trough)
    pub front_dark_recesses: MeshData,
    /// Brushed stainless-steel 5 countersunk screw heads on front shell
    pub front_screws_chrome: MeshData,
    /// Cover-accent micro-indicators on front shell (header Side-A color bar & nameplate zero-index pip)
    pub front_accent_pips: MeshData,

    /// Side-A (`+Z`) Twin Full Uncropped 1:1 Square Front Covers (`38 x 38 mm`) at locked coordinates (`z = +4.18 mm`)
    pub cover_square_front: MeshData,
    /// Side-B (`-Z`) Expanded Ultra-HD SDF-Masked Center-Cropped Cover (`95.6 x 59.6 mm`)
    pub back_masked_cover: MeshData,

    /// Spinning 3-Spoke Open-Reel Anodized Metallic Flanges (`Ø 35.8 mm`)
    pub reel_metallic_flange: MeshData,
    /// Spinning Compact Drive Hub with 6 Tapered Trapezoidal IEC Splines (`R_bore = 2.48..3.74 mm`)
    pub reel_splined_hub: MeshData,
    /// Spinning Deep Matte-Obsidian Spindle Well Backing Core (`R = 0..3.76 mm`, prevents shell color bleed inside bore!)
    pub reel_dark_core: MeshData,
    /// Spinning Machined Stainless Center Pilot Collar (`R = 0.68..1.14 mm` inside dark spindle well)
    pub reel_pilot_chrome: MeshData,
    /// Flush recessed C-clamp anchor ring (`R = 8.2..9.85 mm`, visible in open-shell inspection)
    pub reel_clamp_accent: MeshData,
    /// Spinning Left Supply Magnetic Tape Pancake (`R = 10.0..17.5 mm`)
    pub tape_pack_left: MeshData,
    /// Spinning Right Take-Up Magnetic Tape Pancake (`R = 10.0..13.9 mm`)
    pub tape_pack_right: MeshData,
    /// Spinning Smooth-Barrel Flanged POM Corner Guide Roller (`R_barrel = 3.30 mm`)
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
    debug_assert!(
        dst.vertices.len() + src.vertices.len() <= u16::MAX as usize,
        "MeshData exceeded u16 vertex index limit"
    );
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

fn push_tri_checked(
    verts: &mut Vec<MeshVertex>,
    indices: &mut Vec<u16>,
    p0: Vec3,
    p1: Vec3,
    p2: Vec3,
    n: Vec3,
) {
    let base = verts.len() as u16;
    verts.push(MeshVertex { pos: p0.to_array(), normal: n.to_array(), uv: [0.0, 0.0] });
    verts.push(MeshVertex { pos: p1.to_array(), normal: n.to_array(), uv: [1.0, 0.0] });
    verts.push(MeshVertex { pos: p2.to_array(), normal: n.to_array(), uv: [0.5, 1.0] });
    if (p1 - p0).cross(p2 - p0).dot(n) >= 0.0 {
        indices.extend_from_slice(&[base, base + 1, base + 2]);
    } else {
        indices.extend_from_slice(&[base, base + 2, base + 1]);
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

/// Builds a precision beveled metallic collar / bezel ring in XY plane (`[z0 .. z1]`) with 45° front inner & outer chamfers
/// so circular bore edges catch crisp studio highlights instead of looking like flat sticker rings.
fn build_beveled_collar_ring(r_in: f32, r_out: f32, z0: f32, z1: f32, bevel: f32, segments: u16) -> MeshData {
    let mut m = empty_mesh();
    let seg = segments.max(24);
    let b = bevel.min((r_out - r_in) * 0.36).min((z1 - z0) * 0.48);
    let z_bevel = z1 - b;
    let r_in_top = r_in + b;
    let r_out_top = r_out - b;

    // Profile loop around cross-section (CCW in (r, z)):
    // 0: (r_in, z0) -> 1: (r_out, z0) -> 2: (r_out, z_bevel) -> 3: (r_out_top, z1) -> 4: (r_in_top, z1) -> 5: (r_in, z_bevel)
    let profile: [(f32, f32, f32, f32); 6] = [
        (r_in, z0, 0.0, -1.0),
        (r_out, z0, 1.0, 0.0),
        (r_out, z_bevel, 0.7071, 0.7071),
        (r_out_top, z1, 0.0, 1.0),
        (r_in_top, z1, -0.7071, 0.7071),
        (r_in, z_bevel, -1.0, 0.0),
    ];

    for p_idx in 0..6 {
        let next_idx = (p_idx + 1) % 6;
        let (ra, za, nr, nz) = profile[p_idx];
        let (rb, zb, _, _) = profile[next_idx];

        for s in 0..seg {
            let a0 = (s as f32 / seg as f32) * TAU;
            let a1 = ((s + 1) as f32 / seg as f32) * TAU;
            let (s0, c0) = a0.sin_cos();
            let (s1, c1) = a1.sin_cos();

            let n0 = Vec3::new(c0 * nr, s0 * nr, nz).normalize_or_zero();
            let n1 = Vec3::new(c1 * nr, s1 * nr, nz).normalize_or_zero();

            let p00 = Vec3::new(c0 * ra, s0 * ra, za);
            let p10 = Vec3::new(c1 * ra, s1 * ra, za);
            let p11 = Vec3::new(c1 * rb, s1 * rb, zb);
            let p01 = Vec3::new(c0 * rb, s0 * rb, zb);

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
                [0.0, 0.0],
                [1.0, 0.0],
                [1.0, 1.0],
                [0.0, 1.0],
            );
        }
    }

    m
}

/// Builds a slightly domed, chamfered countersunk screw head (`R = r_head`, `[z0 .. z1]`).
fn build_countersunk_screw_head(r_head: f32, z0: f32, z1: f32, segments: u16) -> MeshData {
    let mut m = empty_mesh();
    let seg = segments.max(20);
    let r_top = r_head * 0.78;
    let z_rim = z0 + (z1 - z0) * 0.58;
    let z_apex = z1 + (z1 - z0) * 0.16;

    let apex_idx = m.vertices.len() as u16;
    m.vertices.push(MeshVertex {
        pos: [0.0, 0.0, z_apex],
        normal: [0.0, 0.0, 1.0],
        uv: [0.5, 0.5],
    });

    for s in 0..seg {
        let a0 = (s as f32 / seg as f32) * TAU;
        let a1 = ((s + 1) as f32 / seg as f32) * TAU;
        let (s0, c0) = a0.sin_cos();
        let (s1, c1) = a1.sin_cos();

        // Outer cylindrical wall
        let n_side0 = Vec3::new(c0, s0, 0.0);
        let n_side1 = Vec3::new(c1, s1, 0.0);
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(c0 * r_head, s0 * r_head, z0),
            Vec3::new(c1 * r_head, s1 * r_head, z0),
            Vec3::new(c1 * r_head, s1 * r_head, z_rim),
            Vec3::new(c0 * r_head, s0 * r_head, z_rim),
            n_side0,
            n_side1,
            n_side1,
            n_side0,
            [0.0, 0.0],
            [1.0, 0.0],
            [1.0, 1.0],
            [0.0, 1.0],
        );

        // Bevel shoulder
        let nb0 = Vec3::new(c0 * 0.62, s0 * 0.62, 0.78).normalize();
        let nb1 = Vec3::new(c1 * 0.62, s1 * 0.62, 0.78).normalize();
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(c0 * r_head, s0 * r_head, z_rim),
            Vec3::new(c1 * r_head, s1 * r_head, z_rim),
            Vec3::new(c1 * r_top, s1 * r_top, z1),
            Vec3::new(c0 * r_top, s0 * r_top, z1),
            nb0,
            nb1,
            nb1,
            nb0,
            [0.0, 0.0],
            [1.0, 0.0],
            [1.0, 1.0],
            [0.0, 1.0],
        );

        // Gentle domed cap triangle to apex
        let nt0 = Vec3::new(c0 * 0.14, s0 * 0.14, 0.99).normalize();
        let nt1 = Vec3::new(c1 * 0.14, s1 * 0.14, 0.99).normalize();
        let i0 = m.vertices.len() as u16;
        m.vertices.push(MeshVertex {
            pos: [c0 * r_top, s0 * r_top, z1],
            normal: nt0.to_array(),
            uv: [0.5 + c0 * 0.5, 0.5 - s0 * 0.5],
        });
        m.vertices.push(MeshVertex {
            pos: [c1 * r_top, s1 * r_top, z1],
            normal: nt1.to_array(),
            uv: [0.5 + c1 * 0.5, 0.5 - s1 * 0.5],
        });
        m.indices.extend_from_slice(&[apex_idx, i0, i0 + 1]);
    }
    m
}

/// Builds a precision tapered trapezoidal spline tooth extending radially inward along `+Y` (or rotated around Z):
/// Root at `y = r_root` (half-width `hw_root`), tip at `y = r_tip` (`r_tip < r_root`, half-width `hw_tip`),
/// spanning `z ∈ [z0 .. z1]` with a subtle front chamfer `bevel_z` at `z1`!
fn build_tapered_spline_tooth(r_tip: f32, r_root: f32, hw_tip: f32, hw_root: f32, z0: f32, z1: f32, bevel_z: f32) -> MeshData {
    let mut m = empty_mesh();
    let bz = bevel_z.min((z1 - z0) * 0.35).min(hw_tip * 0.45);
    let zm = z1 - bz;

    // Bottom (`z0`) and mid (`zm`) corners in XY:
    // 0: (-hw_tip, r_tip), 1: (hw_tip, r_tip), 2: (hw_root, r_root), 3: (-hw_root, r_root)
    let b2 = [
        Vec2::new(-hw_tip, r_tip),
        Vec2::new(hw_tip, r_tip),
        Vec2::new(hw_root, r_root),
        Vec2::new(-hw_root, r_root),
    ];
    // Inset top (`z1`) corners for crisp 45° front catchlight
    let t2 = [
        Vec2::new(-(hw_tip - bz * 0.65), r_tip + bz * 0.75),
        Vec2::new(hw_tip - bz * 0.65, r_tip + bz * 0.75),
        Vec2::new(hw_root - bz * 0.55, r_root),
        Vec2::new(-(hw_root - bz * 0.55), r_root),
    ];

    // +Z front face
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(t2[0].x, t2[0].y, z1),
        Vec3::new(t2[1].x, t2[1].y, z1),
        Vec3::new(t2[2].x, t2[2].y, z1),
        Vec3::new(t2[3].x, t2[3].y, z1),
        Vec3::Z,
        Vec3::Z,
        Vec3::Z,
        Vec3::Z,
        [0.0, 0.0],
        [1.0, 0.0],
        [1.0, 1.0],
        [0.0, 1.0],
    );
    // -Z back face
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(b2[1].x, b2[1].y, z0),
        Vec3::new(b2[0].x, b2[0].y, z0),
        Vec3::new(b2[3].x, b2[3].y, z0),
        Vec3::new(b2[2].x, b2[2].y, z0),
        Vec3::NEG_Z,
        Vec3::NEG_Z,
        Vec3::NEG_Z,
        Vec3::NEG_Z,
        [0.0, 0.0],
        [1.0, 0.0],
        [1.0, 1.0],
        [0.0, 1.0],
    );

    // 4 sides + 3 front bevels (sides 0=tip, 1=right flank, 2=root, 3=left flank)
    for i in 0..4 {
        let j = (i + 1) % 4;
        let edge = b2[j] - b2[i];
        // Outward 2D normal for CCW loop (0->1->2->3): `(edge.y, -edge.x)`? Let's check:
        // 0->1: `(2*hw_tip, 0)` -> `(0, -2*hw_tip)` = `-Y` (inward toward bore center = outward of tooth!). Correct!
        let n_side = Vec3::new(edge.y, -edge.x, 0.0).normalize_or_zero();
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(b2[i].x, b2[i].y, z0),
            Vec3::new(b2[j].x, b2[j].y, z0),
            Vec3::new(b2[j].x, b2[j].y, zm),
            Vec3::new(b2[i].x, b2[i].y, zm),
            n_side,
            n_side,
            n_side,
            n_side,
            [0.0, 0.0],
            [1.0, 0.0],
            [1.0, 1.0],
            [0.0, 1.0],
        );

        let n_bev = (n_side + Vec3::Z).normalize_or_zero();
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(b2[i].x, b2[i].y, zm),
            Vec3::new(b2[j].x, b2[j].y, zm),
            Vec3::new(t2[j].x, t2[j].y, z1),
            Vec3::new(t2[i].x, t2[i].y, z1),
            n_bev,
            n_bev,
            n_bev,
            n_bev,
            [0.0, 0.0],
            [1.0, 0.0],
            [1.0, 1.0],
            [0.0, 1.0],
        );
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

/// Builds a rectangular plate `[x0..x1] x [y0..y1]` extruded `z_thickness` with a **TRUE CIRCULAR THROUGH-HOLE**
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

/// Builds a continuous 3.81 mm wide magnetic tape ribbon along `(x, y)` waypoints.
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
    let st = seg_per_side.max(12);
    let total = st * 4;
    let gw = (gx1 - gx0).max(1e-5);
    let gh = (gy1 - gy0).max(1e-5);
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
fn circle_outer_tangent_angle(c1: Vec2, r1: f32, c2: Vec2, r2: f32, sign: f32) -> f32 {
    let d = c2 - c1;
    let dist = d.length().max(1e-4);
    let alpha = d.y.atan2(d.x);
    let cos_beta = ((r1 - r2) / dist).clamp(-0.999, 0.999);
    alpha + sign * cos_beta.acos()
}

/// Builds a sharp, coplanar axis-aligned box `[x0..x1] x [y0..y1] x [z0..z1]` with zero internal seam chamfers.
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

/// Samples a closed CCW rounded-rectangle contour `[-hx..+hx] x [-hy..+hy]` with corner radius `r`.
/// Returns `(point, outward_2d_normal)` with `4 * (arc_steps + 1) + 1` vertices (last == first).
fn sample_rounded_rect_loop(hx: f32, hy: f32, r: f32, arc_steps: usize) -> Vec<(Vec2, Vec2)> {
    let rad = r.clamp(0.0, hx.min(hy) * 0.95);
    let st = arc_steps.max(4);
    let corners = [
        (Vec2::new(hx - rad, hy - rad), 0.0f32),
        (Vec2::new(-(hx - rad), hy - rad), FRAC_PI_2),
        (Vec2::new(-(hx - rad), -(hy - rad)), PI),
        (Vec2::new(hx - rad, -(hy - rad)), 3.0 * FRAC_PI_2),
    ];
    let mut pts = Vec::with_capacity(4 * (st + 1) + 1);
    for &(c, a0) in &corners {
        for s in 0..=st {
            let a = a0 + (s as f32 / st as f32) * FRAC_PI_2;
            let (sa, ca) = a.sin_cos();
            let dir = Vec2::new(ca, sa);
            pts.push((c + dir * rad, dir));
        }
    }
    let first = pts[0];
    pts.push(first);
    pts
}

/// Builds a 100% SEALED 360° Rounded-Corner Cassette Shell Perimeter Rim (`is_front = true` -> `+Z`, `false` -> `-Z`):
/// - Outer footprint: `100.4 x 63.8 mm` (`hx = 50.20, hy = 31.90`), corner radius `R = 2.40 mm`.
/// - Includes a `0.58 mm` 45° outer front/rear bevel AND a `0.20 mm` center parting-line groove at `z = ±0.08 mm`!
/// - Inner cavity boundary sits cleanly at `hx_in = 48.20 mm, hy_in = 29.90 mm` (`R_in = 0.80 mm`),
///   merging seamlessly with the internal faceplate tiles with ZERO open bottom gap!
fn build_sealed_rounded_perimeter_rim(is_front: bool) -> MeshData {
    let mut m = empty_mesh();
    let sign = if is_front { 1.0f32 } else { -1.0f32 };
    let arc_steps = 6usize;

    let hx_out = 50.20 * MM;
    let hy_out = 31.90 * MM;
    let r_out = 2.40 * MM;

    let bev_out = 0.58 * MM;
    let seam_bev = 0.22 * MM;

    let hx_in = 48.20 * MM;
    let hy_in = 29.90 * MM;
    let r_in = 0.80 * MM;

    // 4 outer/front Z stations from center seam (`±0.06 mm`) to outer face (`±4.50 mm`):
    // Ring 0 (parting seam lip): inset by `seam_bev` at `z = sign * 0.06`
    // Ring 1 (side wall start): full outer contour at `z = sign * 0.28`
    // Ring 2 (side wall end):   full outer contour at `z = sign * 3.92`
    // Ring 3 (outer bevel top): inset by `bev_out` at `z = sign * 4.50`
    // Ring 4 (inner face rim):  inner cavity contour at `z = sign * 4.50`
    // Ring 5 (inner wall base): inner cavity contour at `z = sign * 0.06`
    let loop_seam = sample_rounded_rect_loop(hx_out - seam_bev, hy_out - seam_bev, (r_out - seam_bev).max(0.4 * MM), arc_steps);
    let loop_outer = sample_rounded_rect_loop(hx_out, hy_out, r_out, arc_steps);
    let loop_bevel = sample_rounded_rect_loop(hx_out - bev_out, hy_out - bev_out, (r_out - bev_out).max(0.6 * MM), arc_steps);
    let loop_inner = sample_rounded_rect_loop(hx_in, hy_in, r_in, arc_steps);

    let z0 = sign * 0.06 * MM;
    let z1 = sign * 0.28 * MM;
    let z2 = sign * 3.92 * MM;
    let z3 = sign * 4.50 * MM;

    let n_count = loop_outer.len() - 1;
    let stitch_loops = |m: &mut MeshData,
                        la: &[(Vec2, Vec2)],
                        za: f32,
                        lb: &[(Vec2, Vec2)],
                        zb: f32,
                        nr_scale: f32,
                        nz_val: f32| {
        for i in 0..n_count {
            let (pa0, na0) = la[i];
            let (pa1, na1) = la[i + 1];
            let (pb0, nb0) = lb[i];
            let (pb1, nb1) = lb[i + 1];

            let n00 = Vec3::new(na0.x * nr_scale, na0.y * nr_scale, nz_val).normalize_or_zero();
            let n10 = Vec3::new(na1.x * nr_scale, na1.y * nr_scale, nz_val).normalize_or_zero();
            let n11 = Vec3::new(nb1.x * nr_scale, nb1.y * nr_scale, nz_val).normalize_or_zero();
            let n01 = Vec3::new(nb0.x * nr_scale, nb0.y * nr_scale, nz_val).normalize_or_zero();

            push_quad_checked(
                &mut m.vertices,
                &mut m.indices,
                Vec3::new(pa0.x, pa0.y, za),
                Vec3::new(pa1.x, pa1.y, za),
                Vec3::new(pb1.x, pb1.y, zb),
                Vec3::new(pb0.x, pb0.y, zb),
                n00,
                n10,
                n11,
                n01,
                [0.0, 0.0],
                [1.0, 0.0],
                [1.0, 1.0],
                [0.0, 1.0],
            );
        }
    };

    // 1) Center parting-line 45° micro-chamfer (`z0 -> z1`)
    stitch_loops(&mut m, &loop_seam, z0, &loop_outer, z1, 0.7071, -sign * 0.7071);
    // 2) Smooth sealed perimeter side wall (`z1 -> z2`) — covers top, bottom, left, right & 4 rounded corners!
    stitch_loops(&mut m, &loop_outer, z1, &loop_outer, z2, 1.0, 0.0);
    // 3) Crisp 45° outer front/rear edge chamfer (`z2 -> z3`)
    stitch_loops(&mut m, &loop_outer, z2, &loop_bevel, z3, 0.7071, sign * 0.7071);
    // 4) Flat coplanar outer face frame (`loop_bevel -> loop_inner` at `z3`)
    stitch_loops(&mut m, &loop_bevel, z3, &loop_inner, z3, 0.0, sign);
    // 5) Inner cavity wall (`z3 -> z0`)
    stitch_loops(&mut m, &loop_inner, z3, &loop_inner, z0, -1.0, 0.0);
    // 6) Parting-line mating lip (`loop_inner -> loop_seam` at `z0`)
    stitch_loops(&mut m, &loop_inner, z0, &loop_seam, z0, 0.0, -sign);

    m
}

/// Builds a 4-sided 45° recessed picture-frame bevel around a rectangular pocket `[x0..x1] x [y0..y1]`:
/// Outer lip `[x0 - bw .. x1 + bw] x [y0 - bw .. y1 + bw]` sits flush at `z_top`,
/// sloping cleanly inward to `[x0 .. x1] x [y0 .. y1]` at `z_floor`!
fn build_recessed_bevel_frame(x0: f32, y0: f32, x1: f32, y1: f32, bw: f32, z_floor: f32, z_top: f32) -> MeshData {
    let mut m = empty_mesh();
    let ox0 = x0 - bw;
    let oy0 = y0 - bw;
    let ox1 = x1 + bw;
    let oy1 = y1 + bw;

    let inner = [
        Vec3::new(x0, y0, z_floor),
        Vec3::new(x1, y0, z_floor),
        Vec3::new(x1, y1, z_floor),
        Vec3::new(x0, y1, z_floor),
    ];
    let outer = [
        Vec3::new(ox0, oy0, z_top),
        Vec3::new(ox1, oy0, z_top),
        Vec3::new(ox1, oy1, z_top),
        Vec3::new(ox0, oy1, z_top),
    ];
    // Inward-facing 45° bevel normals for bottom, right, top, left slopes
    let normals = [
        Vec3::new(0.0, 0.7071, 0.7071),
        Vec3::new(-0.7071, 0.0, 0.7071),
        Vec3::new(0.0, -0.7071, 0.7071),
        Vec3::new(0.7071, 0.0, 0.7071),
    ];

    for s in 0..4 {
        let next = (s + 1) % 4;
        let n = normals[s];
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            outer[s],
            outer[next],
            inner[next],
            inner[s],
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
    m
}

/// Builds the iconic IEC Compact Cassette **Raised Trapezoid Bulkhead** on the lower front shell (`[z_base .. z_top]`):
/// - Bottom width `w_bot` at `y_bot`, narrower top width `w_top` at `y_top`,
/// - Clean 45° beveled flanks (`bevel_inset`) all around so light catches all four trapezoid edges!
fn build_raised_trapezoid_bulkhead(
    w_bot: f32,
    w_top: f32,
    y_bot: f32,
    y_top: f32,
    z_base: f32,
    z_top: f32,
    bevel_inset: f32,
) -> MeshData {
    let mut m = empty_mesh();
    let hb0 = w_bot * 0.5;
    let ht0 = w_top * 0.5;
    let hb1 = (hb0 - bevel_inset).max(1.0 * MM);
    let ht1 = (ht0 - bevel_inset).max(1.0 * MM);
    let yb1 = y_bot + bevel_inset;
    let yt1 = y_top - bevel_inset;

    let base_pts = [
        Vec3::new(-hb0, y_bot, z_base),
        Vec3::new(hb0, y_bot, z_base),
        Vec3::new(ht0, y_top, z_base),
        Vec3::new(-ht0, y_top, z_base),
    ];
    let top_pts = [
        Vec3::new(-hb1, yb1, z_top),
        Vec3::new(hb1, yb1, z_top),
        Vec3::new(ht1, yt1, z_top),
        Vec3::new(-ht1, yt1, z_top),
    ];

    // Flat front plateau (`+Z`)
    push_quad_checked(
        &mut m.vertices,
        &mut m.indices,
        top_pts[0],
        top_pts[1],
        top_pts[2],
        top_pts[3],
        Vec3::Z,
        Vec3::Z,
        Vec3::Z,
        Vec3::Z,
        [0.0, 1.0],
        [1.0, 1.0],
        [1.0, 0.0],
        [0.0, 0.0],
    );

    // 4 beveled flanks
    for i in 0..4 {
        let j = (i + 1) % 4;
        let e1 = base_pts[j] - base_pts[i];
        let e2 = top_pts[i] - base_pts[i];
        let n = e1.cross(e2).normalize_or_zero();
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            base_pts[i],
            base_pts[j],
            top_pts[j],
            top_pts[i],
            n,
            n,
            n,
            n,
            [0.0, 1.0],
            [1.0, 1.0],
            [1.0, 0.0],
            [0.0, 0.0],
        );
    }

    m
}

/// Builds a hollow rectangular bezel frame centered at `(0,0,0)` with outer size `(ow, oh)`, border width `bw`, thickness `tz`.
fn build_hollow_rect_frame(ow: f32, oh: f32, bw: f32, tz: f32, bevel: f32) -> MeshData {
    let mut m = empty_mesh();
    let hy = (oh - bw) * 0.5;
    let hx = (ow - bw) * 0.5;
    let inner_h = (oh - 2.0 * bw).max(0.2 * MM);
    // Top & bottom bars
    append_mesh(&mut m, &build_chamfer_box(ow, bw, tz, bevel), Mat4::from_translation(Vec3::new(0.0, hy, 0.0)));
    append_mesh(&mut m, &build_chamfer_box(ow, bw, tz, bevel), Mat4::from_translation(Vec3::new(0.0, -hy, 0.0)));
    // Left & right bars
    append_mesh(&mut m, &build_chamfer_box(bw, inner_h + 0.12 * MM, tz, bevel), Mat4::from_translation(Vec3::new(-hx, 0.0, 0.0)));
    append_mesh(&mut m, &build_chamfer_box(bw, inner_h + 0.12 * MM, tz, bevel), Mat4::from_translation(Vec3::new(hx, 0.0, 0.0)));
    m
}

/// Builds a crisp extruded left-pointing triangle arrow (`◀`) centered at `(0,0,0)` with width `w`, height `h`, thickness `tz`.
fn build_left_triangle_arrow(w: f32, h: f32, tz: f32) -> MeshData {
    let mut m = empty_mesh();
    let hz = tz * 0.5;
    let p_tip = Vec2::new(-w * 0.5, 0.0);
    let p_top = Vec2::new(w * 0.5, h * 0.5);
    let p_bot = Vec2::new(w * 0.5, -h * 0.5);
    let pts = [p_tip, p_bot, p_top];

    push_tri_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(pts[0].x, pts[0].y, hz),
        Vec3::new(pts[1].x, pts[1].y, hz),
        Vec3::new(pts[2].x, pts[2].y, hz),
        Vec3::Z,
    );
    push_tri_checked(
        &mut m.vertices,
        &mut m.indices,
        Vec3::new(pts[0].x, pts[0].y, -hz),
        Vec3::new(pts[2].x, pts[2].y, -hz),
        Vec3::new(pts[1].x, pts[1].y, -hz),
        Vec3::NEG_Z,
    );
    for i in 0..3 {
        let j = (i + 1) % 3;
        let e = pts[j] - pts[i];
        let n = Vec3::new(e.y, -e.x, 0.0).normalize_or_zero();
        push_quad_checked(
            &mut m.vertices,
            &mut m.indices,
            Vec3::new(pts[i].x, pts[i].y, -hz),
            Vec3::new(pts[j].x, pts[j].y, -hz),
            Vec3::new(pts[j].x, pts[j].y, hz),
            Vec3::new(pts[i].x, pts[i].y, hz),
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
    m
}

/// Builds a crisp geometric `A` relief monogram centered at `(0,0,0)` (`width = 2.4 mm, height = 2.6 mm`).
fn build_side_a_monogram(tz: f32) -> MeshData {
    let mut m = empty_mesh();
    let leg = build_chamfer_box(0.46 * MM, 2.65 * MM, tz, 0.06 * MM);
    append_mesh(
        &mut m,
        &leg,
        Mat4::from_translation(Vec3::new(-0.52 * MM, 0.0, 0.0)) * Mat4::from_rotation_z(-0.22),
    );
    append_mesh(
        &mut m,
        &leg,
        Mat4::from_translation(Vec3::new(0.52 * MM, 0.0, 0.0)) * Mat4::from_rotation_z(0.22),
    );
    // Apex cap + horizontal crossbar
    append_mesh(
        &mut m,
        &build_chamfer_box(0.62 * MM, 0.42 * MM, tz, 0.06 * MM),
        Mat4::from_translation(Vec3::new(0.0, 1.12 * MM, 0.0)),
    );
    append_mesh(
        &mut m,
        &build_chamfer_box(1.36 * MM, 0.40 * MM, tz, 0.06 * MM),
        Mat4::from_translation(Vec3::new(0.0, -0.32 * MM, 0.0)),
    );
    m
}

/// Builds a **100% Sealed Rounded-Corner Shell Half** (`is_front = true` -> `+Z`, `false` -> `-Z`)
/// with authentic IEC industrial features:
/// - 360° sealed rounded-corner perimeter (`R = 2.40 mm`) with 45° outer chamfer & parting-line groove
/// - Side-edge tactile grip knurling (`7` ribs on left & right lower flanks) + top write-protect tab reliefs
/// - Front (`+Z`):
///   1) Recessed top Side-A header channel (`x ∈ [-40.25..+40.25], y ∈ [+24.65..+28.25], z = +4.30 mm`),
///   2) Two `38.0 x 38.0 mm` recessed cover pockets (`z_floor = +4.14 mm`) framed by 45° inner picture-frame bevels,
///      each with ONLY a compact `R = 3.88 mm` spindle bore,
///   3) Machined vertical micro-grooves on the center pillar & outer margins,
///   4) Iconic raised bottom **Trapezoid Bulkhead** (`z = +4.50 -> +5.08 mm`) over a 100% sealed lower wall!
fn build_sealed_cassette_shell_half(is_front: bool) -> MeshData {
    let mut m = empty_mesh();
    let sign = if is_front { 1.0f32 } else { -1.0f32 };

    // 1. 360° Sealed Rounded-Corner Perimeter Rim (ZERO open bottom gap!)
    append_mesh(&mut m, &build_sealed_rounded_perimeter_rim(is_front), Mat4::IDENTITY);

    // 2. Side-Edge Tactile Grip Knurling (7 precision horizontal grip ribs on left & right lower edges)
    let rib_z_center = sign * 2.15 * MM;
    let rib_z_span = 3.25 * MM;
    for k in 0..7 {
        let ry = (-22.60 + (k as f32) * 2.65) * MM;
        for &sx in &[-1.0f32, 1.0f32] {
            append_mesh(
                &mut m,
                &build_chamfer_box(0.46 * MM, 1.15 * MM, rib_z_span, 0.14 * MM),
                Mat4::from_translation(Vec3::new(sx * 50.22 * MM, ry, rib_z_center)),
            );
        }
    }

    // 3. Top-Edge Write-Protect Tab Reliefs & Sealed Bottom-Edge Mold Details
    for &sx in &[-1.0f32, 1.0f32] {
        // Subtle write-protect tab lug recessed along top edge (`x = ±39.5 mm`)
        append_mesh(
            &mut m,
            &build_chamfer_box(4.40 * MM, 0.36 * MM, 2.80 * MM, 0.08 * MM),
            Mat4::from_translation(Vec3::new(sx * 39.50 * MM, 31.88 * MM, sign * 1.85 * MM)),
        );
        // Sealed bottom outer reinforcement ribs (`y = -31.88 mm`, non-penetrating tactile detail)
        append_mesh(
            &mut m,
            &build_chamfer_box(16.0 * MM, 0.32 * MM, 2.60 * MM, 0.08 * MM),
            Mat4::from_translation(Vec3::new(sx * 18.50 * MM, -31.88 * MM, sign * 2.10 * MM)),
        );
    }

    if is_front {
        let z_in = 3.48 * MM;
        let z_out = 4.50 * MM;
        let z_hdr_floor = 4.30 * MM;
        let z_pocket = 4.14 * MM;
        let bw = 0.45 * MM;

        // =====================================================================
        // A. Top Header Zone (`y ∈ [+21.65 .. +29.95]`) with True Recessed Header Channel
        //    Channel spans `x ∈ [-40.25 .. +40.25], y ∈ [+24.65 .. +28.25]` (aligned 1:1 with twin covers!)
        // =====================================================================
        // Upper strip above channel (`y ∈ [+28.25 .. +29.95]`)
        append_mesh(&mut m, &build_coplanar_box(-48.25 * MM, 28.25 * MM, z_in, 48.25 * MM, 29.95 * MM, z_out), Mat4::IDENTITY);
        // Strip between twin cover bevels and header channel (`y ∈ [+21.65 .. +24.65]`)
        append_mesh(&mut m, &build_coplanar_box(-48.25 * MM, 21.65 * MM, z_in, 48.25 * MM, 24.65 * MM, z_out), Mat4::IDENTITY);
        // Left & right header end blocks flanking the channel (`|x| ∈ [40.25 .. 48.25], y ∈ [+24.65 .. +28.25]`)
        append_mesh(&mut m, &build_coplanar_box(-48.25 * MM, 24.65 * MM, z_in, -40.25 * MM, 28.25 * MM, z_out), Mat4::IDENTITY);
        append_mesh(&mut m, &build_coplanar_box(40.25 * MM, 24.65 * MM, z_in, 48.25 * MM, 28.25 * MM, z_out), Mat4::IDENTITY);
        // Recessed header channel floor (`z ∈ [3.48 .. 4.30]`) + crisp bevel lip
        append_mesh(&mut m, &build_coplanar_box(-40.25 * MM, 24.65 * MM, z_in, 40.25 * MM, 28.25 * MM, z_hdr_floor), Mat4::IDENTITY);
        append_mesh(
            &mut m,
            &build_recessed_bevel_frame(-40.05 * MM, 24.85 * MM, 40.05 * MM, 28.05 * MM, 0.20 * MM, z_hdr_floor, z_out),
            Mat4::IDENTITY,
        );

        // =====================================================================
        // B. Twin Cover Band (`y ∈ [-17.25 .. +21.65]`):
        //    100% seamless coplanar left margin, center divider & right margin (zero horizontal tile seams!)
        // =====================================================================
        append_mesh(&mut m, &build_coplanar_box(-48.25 * MM, -17.25 * MM, z_in, -40.70 * MM, 21.65 * MM, z_out), Mat4::IDENTITY);
        append_mesh(&mut m, &build_coplanar_box(-1.80 * MM, -17.25 * MM, z_in, 1.80 * MM, 21.65 * MM, z_out), Mat4::IDENTITY);
        append_mesh(&mut m, &build_coplanar_box(40.70 * MM, -17.25 * MM, z_in, 48.25 * MM, 21.65 * MM, z_out), Mat4::IDENTITY);

        // Clean chamfered vertical architectural accent ribs on left/right margins & center divider
        for &vx in &[-45.80 * MM, 0.0, 45.80 * MM] {
            append_mesh(
                &mut m,
                &build_chamfer_box(0.42 * MM, 33.6 * MM, 0.16 * MM, 0.08 * MM),
                Mat4::from_translation(Vec3::new(vx, 2.20 * MM, z_out + 0.04 * MM)),
            );
        }

        // 45° Picture-Frame Inner Bevels framing BOTH locked `38.0 x 38.0 mm` Square Covers!
        append_mesh(
            &mut m,
            &build_recessed_bevel_frame(-40.25 * MM, -16.80 * MM, -2.25 * MM, 21.20 * MM, bw, z_pocket, z_out),
            Mat4::IDENTITY,
        );
        append_mesh(
            &mut m,
            &build_recessed_bevel_frame(2.25 * MM, -16.80 * MM, 40.25 * MM, 21.20 * MM, bw, z_pocket, z_out),
            Mat4::IDENTITY,
        );

        // Recessed Cover Pocket Backing Plates (`z ∈ [3.48 .. 4.14 mm]`, compact `R = 3.88 mm` center bore only!)
        let pocket_thick = z_pocket - z_in;
        let z_pocket_mid = (z_in + z_pocket) * 0.5;
        append_mesh(
            &mut m,
            &build_rect_with_round_hole(-40.70 * MM, -17.25 * MM, -1.80 * MM, 21.65 * MM, -21.25 * MM, 2.20 * MM, 3.88 * MM, pocket_thick, 14),
            Mat4::from_translation(Vec3::new(0.0, 0.0, z_pocket_mid)),
        );
        append_mesh(
            &mut m,
            &build_rect_with_round_hole(1.80 * MM, -17.25 * MM, 40.70 * MM, 21.65 * MM, 21.25 * MM, 2.20 * MM, 3.88 * MM, pocket_thick, 14),
            Mat4::from_translation(Vec3::new(0.0, 0.0, z_pocket_mid)),
        );

        // =====================================================================
        // C. 100% Sealed Lower Band (`y ∈ [-29.95 .. -17.25]`) + Iconic Raised Trapezoid Bulkhead (`z -> +5.08 mm`)
        // =====================================================================
        append_mesh(&mut m, &build_coplanar_box(-48.25 * MM, -29.95 * MM, z_in, 48.25 * MM, -17.25 * MM, z_out), Mat4::IDENTITY);
        append_mesh(
            &mut m,
            &build_raised_trapezoid_bulkhead(
                69.20 * MM,
                61.80 * MM,
                -30.55 * MM,
                -18.30 * MM,
                4.48 * MM,
                5.08 * MM,
                0.58 * MM,
            ),
            Mat4::IDENTITY,
        );
    } else {
        // Rear (`-Z`) 100% Solid Sealed Backing Plate (`[-48.25..+48.25] x [-29.95..+29.95]`, `z ∈ [-4.50 .. -3.48 mm]`)
        // Merges flush with the `-4.50 mm` rounded rear perimeter rim!
        append_mesh(
            &mut m,
            &build_coplanar_box(-48.25 * MM, -29.95 * MM, -4.50 * MM, 48.25 * MM, 29.95 * MM, -3.48 * MM),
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

/// Builds the Redesigned **Compact Multi-Layer Precision Reel Hub** (`R_bore = 2.48..3.74 mm`):
/// - `hub`: Outer internal tape barrel (`R = 3.80..10.0 mm`, `z ∈ [-2.0..+2.0]`) + stepped inner drive collar (`R = 3.34..3.74 mm`)
///          + **6 Sleek Tapered Trapezoidal IEC Drive Splines** (`R = 2.48..3.42 mm`, `z ∈ [-3.85..+4.12 mm]`)!
/// - `dark_core`: Deep matte-obsidian spindle well backing floor (`R = 0..3.76 mm`, `z ∈ [-2.30..+2.45 mm]`) — eliminates shell color bleed!
/// - `pilot_chrome`: Machined stainless center pilot ring (`R = 0.68..1.14 mm`, `z ∈ [+2.45..+2.86 mm]`)!
/// - `clamp`: Recessed C-clamp anchor sector (`R = 8.2..9.85 mm`) visible when shell opens.
fn build_precision_reel_hub_assembly() -> (MeshData, MeshData, MeshData, MeshData) {
    let mut hub = empty_mesh();
    let mut dark_core = empty_mesh();
    let mut pilot_chrome = empty_mesh();
    let mut clamp = empty_mesh();

    // 1) Internal smooth tape-winding barrel (hidden behind cover when closed, revealed when open)
    append_mesh(&mut hub, &build_xy_disc(3.68 * MM, 10.0 * MM, 4.0 * MM, 56), Mat4::IDENTITY);
    // 2) Ultra-slim precision drive collar (`R = 3.52 .. 3.76 mm`, `z ∈ [-3.85 .. +4.12 mm]`)
    let z_collar_span = 7.97 * MM;
    let z_collar_mid = 0.135 * MM;
    append_mesh(
        &mut hub,
        &build_xy_disc(3.52 * MM, 3.76 * MM, z_collar_span, 48),
        Mat4::from_translation(Vec3::new(0.0, 0.0, z_collar_mid)),
    );

    // 3) 6 Crisp Tapered Trapezoidal IEC Drive Splines projecting cleanly over the deep matte-obsidian bore well!
    let spline = build_tapered_spline_tooth(
        2.54 * MM,
        3.58 * MM,
        0.24 * MM,
        0.40 * MM,
        -3.85 * MM,
        4.12 * MM,
        0.14 * MM,
    );
    for k in 0..6 {
        let ang = (k as f32) * (TAU / 6.0);
        append_mesh(&mut hub, &spline, Mat4::from_rotation_z(ang));
    }

    // 4) Deep Matte-Obsidian Spindle Socket Floor (`R = 0 .. 3.76 mm`, `z ∈ [-2.30 .. +2.35 mm]`)
    append_mesh(
        &mut dark_core,
        &build_xy_disc(0.0, 3.76 * MM, 4.65 * MM, 44),
        Mat4::from_translation(Vec3::new(0.0, 0.0, 0.025 * MM)),
    );

    // 5) Center Machined Stainless Pilot Ring (`R = 0.62 .. 1.02 mm`, `z ∈ [+2.35 .. +2.74 mm]`)
    append_mesh(
        &mut pilot_chrome,
        &build_beveled_collar_ring(0.62 * MM, 1.02 * MM, 2.35 * MM, 2.74 * MM, 0.09 * MM, 32),
        Mat4::IDENTITY,
    );

    // 6) Internal C-Clamp Tape Anchor
    append_mesh(
        &mut clamp,
        &build_xy_sector(8.2 * MM, 9.85 * MM, 4.3 * MM, -0.70, 0.70, 12),
        Mat4::IDENTITY,
    );

    (hub, dark_core, pilot_chrome, clamp)
}

/// Builds a Smooth-Barrel Flanged Corner Guide Roller (`R_barrel = 3.30 mm`).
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
    // 1. ALL-INTERNAL SKELETON & HARMONIZED FASTENING PILLARS (REVEALED WHEN OPEN)
    // =========================================================================
    append_mesh(
        &mut internal_skeleton,
        &build_chamfer_box(86.0 * MM, 1.4 * MM, 3.6 * MM, 0.25 * MM),
        Mat4::from_translation(Vec3::new(0.0, 29.0 * MM, 0.0)),
    );
    for &sx in &[-1.0f32, 1.0f32] {
        append_mesh(
            &mut internal_skeleton,
            &build_chamfer_box(1.4 * MM, 42.5 * MM, 3.6 * MM, 0.25 * MM),
            Mat4::from_translation(Vec3::new(sx * 47.0 * MM, 6.25 * MM, 0.0)),
        );
        append_mesh(
            &mut internal_skeleton,
            &build_xy_sector(19.0 * MM, 19.6 * MM, 3.2 * MM, 68.0_f32.to_radians(), 112.0_f32.to_radians(), 12),
            Mat4::from_translation(Vec3::new(sx * 21.25 * MM, 2.20 * MM, 0.0)),
        );
        append_mesh(
            &mut internal_fasteners,
            &build_xy_disc(1.50 * MM, 2.15 * MM, 6.8 * MM, 22),
            Mat4::from_translation(Vec3::new(sx * 23.80 * MM, -24.60 * MM, 0.0)),
        );
    }

    for &(px, py) in &[
        (-45.80 * MM, 27.60 * MM),
        (45.80 * MM, 27.60 * MM),
        (-45.80 * MM, -27.60 * MM),
        (45.80 * MM, -27.60 * MM),
        (0.0 * MM, -20.20 * MM),
    ] {
        append_mesh(
            &mut internal_fasteners,
            &build_xy_disc(0.55 * MM, 1.45 * MM, 6.8 * MM, 22),
            Mat4::from_translation(Vec3::new(px, py, 0.0)),
        );
    }

    // =========================================================================
    // 2. INTERNAL SHIELD, COPPER SPRING, FELT PAD & SMOOTH TANGENT GUIDE PINS
    // =========================================================================
    append_mesh(
        &mut internal_dark,
        &build_chamfer_box(10.2 * MM, 2.2 * MM, 3.6 * MM, 0.25 * MM),
        Mat4::from_translation(Vec3::new(0.0, -25.80 * MM, 0.0)),
    );
    append_mesh(
        &mut copper_brass,
        &build_chamfer_box(15.6 * MM, 0.36 * MM, 3.4 * MM, 0.08 * MM),
        Mat4::from_translation(Vec3::new(0.0, -27.30 * MM, 0.0)),
    );
    append_mesh(
        &mut pressure_pad_felt,
        &build_chamfer_box(4.4 * MM, 1.65 * MM, 3.6 * MM, 0.22 * MM),
        Mat4::from_translation(Vec3::new(0.0, -28.35 * MM, 0.0)),
    );

    for &roller_c in &[CASSETTE_LEFT_ROLLER, CASSETTE_RIGHT_ROLLER] {
        append_mesh(&mut internal_pins_chrome, &build_xy_disc(0.0, 1.08 * MM, 6.8 * MM, 16), Mat4::from_translation(roller_c));
        append_mesh(&mut copper_brass, &build_xy_disc(1.08 * MM, 1.72 * MM, 3.9 * MM, 20), Mat4::from_translation(roller_c));
    }

    for &idler_c in &[CASSETTE_LEFT_IDLER, CASSETTE_RIGHT_IDLER, CASSETTE_CENTER_IDLER] {
        append_mesh(&mut internal_pins_chrome, &build_xy_disc(0.0, 0.95 * MM, 6.4 * MM, 16), Mat4::from_translation(idler_c));
        append_mesh(&mut copper_brass, &build_xy_disc(0.95 * MM, 1.50 * MM, 3.8 * MM, 18), Mat4::from_translation(idler_c));
    }

    // 4 Smooth Cylindrical Tape-Guide Pins (`R = 0.75 mm`, kept strictly inside the sealed `-30.10 mm` bottom inner wall!)
    let pin_outer_l = Vec2::new(-34.00, -27.85);
    let pin_inner_l = Vec2::new(-14.60, -28.45);
    let pin_inner_r = Vec2::new(14.60, -28.45);
    let pin_outer_r = Vec2::new(34.00, -27.85);
    for &p in &[pin_outer_l, pin_inner_l, pin_inner_r, pin_outer_r] {
        append_mesh(
            &mut internal_pins_chrome,
            &build_xy_disc(0.0, 0.75 * MM, 5.4 * MM, 16),
            Mat4::from_translation(Vec3::new(p.x * MM, p.y * MM, 0.0)),
        );
    }

    // =========================================================================
    // 3. ANALYTICAL TANGENT & CIRCULAR-ARC 3.81 mm MAGNETIC TAPE PATH (100% SEALED INSIDE!)
    // =========================================================================
    let tape_pack_left = build_xy_disc(10.0 * MM, REEL_LEFT_PACK_RADIUS_MM * MM, 3.81 * MM, 64);
    let tape_pack_right = build_xy_disc(10.0 * MM, REEL_RIGHT_PACK_RADIUS_MM * MM, 3.81 * MM, 64);

    let c_spool_l = Vec2::new(-21.25, 2.20);
    let c_roll_l = Vec2::new(-41.60, -24.80);
    let c_roll_r = Vec2::new(41.60, -24.80);
    let c_spool_r = Vec2::new(21.25, 2.20);
    let r_roll_wrap = GUIDE_ROLLER_RADIUS_MM + 0.10;
    let r_pin_wrap = 0.85;

    let phi_l = circle_outer_tangent_angle(c_spool_l, REEL_LEFT_PACK_RADIUS_MM, c_roll_l, r_roll_wrap, -1.0);
    let phi_r = circle_outer_tangent_angle(c_spool_r, REEL_RIGHT_PACK_RADIUS_MM, c_roll_r, r_roll_wrap, 1.0);

    let mut ribbon_mm: Vec<Vec2> = Vec::with_capacity(56);
    ribbon_mm.push(c_spool_l + Vec2::new(phi_l.cos(), phi_l.sin()) * REEL_LEFT_PACK_RADIUS_MM);

    let end_l = 262.0_f32.to_radians();
    let start_l = if phi_l < 0.0 { phi_l + TAU } else { phi_l };
    for s in 0..=16 {
        let a = start_l + (end_l - start_l) * (s as f32 / 16.0);
        ribbon_mm.push(c_roll_l + Vec2::new(a.cos(), a.sin()) * r_roll_wrap);
    }
    for &deg in &[252.0f32, 266.0, 276.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_outer_l + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }
    for &deg in &[262.0f32, 268.0, 270.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_inner_l + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }
    // Taut span at `y = -29.32 mm`, cleanly `0.78 mm` INSIDE the sealed `-30.10 mm` bottom inner wall!
    ribbon_mm.push(Vec2::new(0.0, -29.32));
    for &deg in &[270.0f32, 272.0, 278.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_inner_r + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }
    for &deg in &[264.0f32, 274.0, 288.0] {
        let a = deg.to_radians();
        ribbon_mm.push(pin_outer_r + Vec2::new(a.cos(), a.sin()) * r_pin_wrap);
    }
    let start_r = -82.0_f32.to_radians();
    for s in 0..=16 {
        let a = start_r + (phi_r - start_r) * (s as f32 / 16.0);
        ribbon_mm.push(c_roll_r + Vec2::new(a.cos(), a.sin()) * r_roll_wrap);
    }
    ribbon_mm.push(c_spool_r + Vec2::new(phi_r.cos(), phi_r.sin()) * REEL_RIGHT_PACK_RADIUS_MM);

    let ribbon_pts: Vec<(f32, f32)> = ribbon_mm.iter().map(|p| (p.x * MM, p.y * MM)).collect();
    let tape_ribbon_path = build_tape_ribbon(&ribbon_pts, 1.905 * MM);

    // =========================================================================
    // 4. SEALED ROUNDED SHELLS, LOCKED TWIN 1:1 COVERS (`R = 3.85 mm` BORE) & MULTI-LAYER EXTERIOR HARDWARE
    // =========================================================================
    let shell_front_crystal = build_sealed_cassette_shell_half(true);
    let shell_rear_crystal = build_sealed_cassette_shell_half(false);

    // Side-A (`+Z`) Two Full Uncropped 1:1 Square Covers (`38.0 x 38.0 mm`), LOCKED at exact coordinates (`z = +4.18 mm`),
    // with compact `R = 3.85 mm` center hole (~54% less visual occlusion than the old `6.55 mm` ring!):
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
            3.85 * MM,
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
            3.85 * MM,
            front_cov_z,
            2.25 * MM,
            40.25 * MM,
            cy0,
            cy1,
            16,
        ),
        Mat4::IDENTITY,
    );

    // Side-B (`-Z`) Expanded Ultra-HD SDF-Masked Center-Cropped Cover (`95.6 x 59.6 mm`) flush on sealed rear plateau (`z = -4.54 mm`)
    let back_masked_cover = build_art_quad(-47.8 * MM, -29.8 * MM, 47.8 * MM, 29.8 * MM, -4.54 * MM, -1.0);

    // -------------------------------------------------------------------------
    // Multi-Layer Exterior Precision Hardware (all transform with `front_m`!)
    // -------------------------------------------------------------------------
    let mut cream_accents = empty_mesh();       // Contrast-protected metallic/satin trim (`palette.cassette_trim`)
    let mut front_dark_recesses = empty_mesh(); // Deep matte-obsidian recesses, slots & bore floors
    let mut front_screws_chrome = empty_mesh(); // Brushed stainless-steel 5 countersunk screw heads
    let mut front_accent_pips = empty_mesh();   // Cover-accent micro-pips (`palette.cassette_accent`)

    // A) 2 Slim Beveled Reel Bore Bezels (`R = 3.78 .. 4.38 mm` -> outer Ø only `8.76 mm`!)
    for &sx in &[-1.0f32, 1.0f32] {
        append_mesh(
            &mut cream_accents,
            &build_beveled_collar_ring(3.78 * MM, 4.38 * MM, 4.19 * MM, 4.46 * MM, 0.12 * MM, 48),
            Mat4::from_translation(Vec3::new(sx * 21.25 * MM, 2.20 * MM, 0.0)),
        );
    }

    // B) 4 Symmetric Trapezoid Bores (2 Capstan Bores + 2 Outer Alignment Guide Bores) — Dark Blind Floors + Slim Beveled Collars!
    for &sx in &[-1.0f32, 1.0f32] {
        // Inner Capstan Bore `(±23.80, -24.60)`
        append_mesh(
            &mut front_dark_recesses,
            &build_xy_disc(0.0, 1.50 * MM, 0.06 * MM, 32),
            Mat4::from_translation(Vec3::new(sx * 23.80 * MM, -24.60 * MM, 5.11 * MM)),
        );
        append_mesh(
            &mut cream_accents,
            &build_beveled_collar_ring(1.46 * MM, 1.92 * MM, 5.08 * MM, 5.26 * MM, 0.08 * MM, 36),
            Mat4::from_translation(Vec3::new(sx * 23.80 * MM, -24.60 * MM, 0.0)),
        );

        // Outer Guide Pin Bore `(±29.20, -26.15)`
        append_mesh(
            &mut front_dark_recesses,
            &build_xy_disc(0.0, 1.10 * MM, 0.06 * MM, 28),
            Mat4::from_translation(Vec3::new(sx * 29.20 * MM, -26.15 * MM, 5.11 * MM)),
        );
        append_mesh(
            &mut cream_accents,
            &build_beveled_collar_ring(1.06 * MM, 1.44 * MM, 5.08 * MM, 5.24 * MM, 0.07 * MM, 32),
            Mat4::from_translation(Vec3::new(sx * 29.20 * MM, -26.15 * MM, 0.0)),
        );
    }

    // C) Trapezoid Center Precision Tape-Index Nameplate Window (`(0.0, -24.25)` — replaces clunky battery grille!)
    let np_y = -24.25 * MM;
    // Dark recessed nameplate backing trough (`28.6 x 3.2 mm`)
    append_mesh(
        &mut front_dark_recesses,
        &build_chamfer_box(28.6 * MM, 3.20 * MM, 0.08 * MM, 0.12 * MM),
        Mat4::from_translation(Vec3::new(0.0, np_y, 5.12 * MM)),
    );
    // Slim metallic outer bezel frame (`29.4 x 3.85 mm`, `0.38 mm` border)
    append_mesh(
        &mut cream_accents,
        &build_hollow_rect_frame(29.4 * MM, 3.85 * MM, 0.38 * MM, 0.18 * MM, 0.06 * MM),
        Mat4::from_translation(Vec3::new(0.0, np_y, 5.17 * MM)),
    );
    // Graduated 5-tick precision audio scale rule + ultra-fine horizontal baseline inside dark trough
    append_mesh(
        &mut cream_accents,
        &build_chamfer_box(19.6 * MM, 0.24 * MM, 0.09 * MM, 0.03 * MM),
        Mat4::from_translation(Vec3::new(1.2 * MM, np_y - 0.68 * MM, 5.19 * MM)),
    );
    for (idx, &tx_mm) in [-8.4f32, -3.6, 1.2, 6.0, 10.8].iter().enumerate() {
        let tick_h = if idx % 2 == 0 { 1.45 * MM } else { 0.92 * MM };
        append_mesh(
            &mut cream_accents,
            &build_chamfer_box(0.34 * MM, tick_h, 0.10 * MM, 0.04 * MM),
            Mat4::from_translation(Vec3::new(tx_mm * MM, np_y - 0.68 * MM + tick_h * 0.5, 5.195 * MM)),
        );
    }
    // Cover-accent zero-index micro-pip on left side of nameplate window
    append_mesh(
        &mut front_accent_pips,
        &build_chamfer_box(1.05 * MM, 1.65 * MM, 0.11 * MM, 0.05 * MM),
        Mat4::from_translation(Vec3::new(-11.8 * MM, np_y, 5.20 * MM)),
    );

    // D) 5 Classic Audiophile Countersunk Phillips Screws (4 corners on `+4.50 mm` + 1 bottom-center on `+5.08 mm` trapezoid)
    let screw_specs: [(f32, f32, f32, f32); 5] = [
        (-45.80 * MM, 27.60 * MM, 4.50 * MM, 0.22),
        (45.80 * MM, 27.60 * MM, 4.50 * MM, -0.48),
        (-45.80 * MM, -27.60 * MM, 4.50 * MM, 0.71),
        (45.80 * MM, -27.60 * MM, 4.50 * MM, -0.26),
        (0.0 * MM, -28.75 * MM, 5.08 * MM, 0.10),
    ];
    for &(sx, sy, sz_base, ang) in &screw_specs {
        // Dark countersunk recess shadow ring (`R = 1.24 .. 1.62 mm`)
        append_mesh(
            &mut front_dark_recesses,
            &build_xy_disc(1.22 * MM, 1.62 * MM, 0.05 * MM, 28),
            Mat4::from_translation(Vec3::new(sx, sy, sz_base + 0.025 * MM)),
        );
        // Brushed stainless countersunk screw head (`R = 1.25 mm`)
        append_mesh(
            &mut front_screws_chrome,
            &build_countersunk_screw_head(1.25 * MM, sz_base + 0.02 * MM, sz_base + 0.13 * MM, 24),
            Mat4::from_translation(Vec3::new(sx, sy, 0.0)),
        );
        // Crisp Phillips cross slot (`+`) rotated at natural tightening angle
        let slot_xf_a = Mat4::from_translation(Vec3::new(sx, sy, sz_base + 0.145 * MM)) * Mat4::from_rotation_z(ang);
        let slot_xf_b = Mat4::from_translation(Vec3::new(sx, sy, sz_base + 0.145 * MM)) * Mat4::from_rotation_z(ang + FRAC_PI_2);
        let slot_bar = build_chamfer_box(1.36 * MM, 0.25 * MM, 0.04 * MM, 0.02 * MM);
        append_mesh(&mut front_dark_recesses, &slot_bar, slot_xf_a);
        append_mesh(&mut front_dark_recesses, &slot_bar, slot_xf_b);
    }

    // E) Top Recessed Header Channel Architectural Relief (`y = +26.45 mm`, inside `z = +4.30 mm` channel!)
    let hdr_y = 26.45 * MM;
    let hdr_z = 4.38 * MM;
    // Left cover-accent Side-A vertical indicator bar
    append_mesh(
        &mut front_accent_pips,
        &build_chamfer_box(1.10 * MM, 2.55 * MM, 0.16 * MM, 0.06 * MM),
        Mat4::from_translation(Vec3::new(-38.65 * MM, hdr_y, hdr_z)),
    );
    // Crisp geometric `A` Side-A monogram
    append_mesh(
        &mut cream_accents,
        &build_side_a_monogram(0.15 * MM),
        Mat4::from_translation(Vec3::new(-35.60 * MM, hdr_y, hdr_z)),
    );
    // Center dual architectural hairlines (`x ∈ [-16.0 .. +16.0 mm]`)
    for &dy in &[-0.48 * MM, 0.48 * MM] {
        append_mesh(
            &mut cream_accents,
            &build_chamfer_box(32.0 * MM, 0.24 * MM, 0.12 * MM, 0.03 * MM),
            Mat4::from_translation(Vec3::new(0.0, hdr_y + dy, 4.36 * MM)),
        );
    }
    // Right tape-direction arrow (`◀`) + dual stereo index bars
    append_mesh(
        &mut cream_accents,
        &build_left_triangle_arrow(2.15 * MM, 2.10 * MM, 0.15 * MM),
        Mat4::from_translation(Vec3::new(34.60 * MM, hdr_y, hdr_z)),
    );
    for (idx, &bx) in [37.40 * MM, 38.55 * MM].iter().enumerate() {
        let bh = if idx == 0 { 2.10 * MM } else { 1.40 * MM };
        append_mesh(
            &mut cream_accents,
            &build_chamfer_box(0.55 * MM, bh, 0.15 * MM, 0.05 * MM),
            Mat4::from_translation(Vec3::new(bx, hdr_y, hdr_z)),
        );
    }

    // =========================================================================
    // 5. SPINNING FLANGES, COMPACT 6-SPLINE HUBS, DARK SOCKET CORES, GUIDE ROLLERS & IDLER GEARS
    // =========================================================================
    let reel_metallic_flange = build_open_reel_flange();
    let (reel_splined_hub, reel_dark_core, reel_pilot_chrome, reel_clamp_accent) = build_precision_reel_hub_assembly();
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
        front_dark_recesses,
        front_screws_chrome,
        front_accent_pips,
        cover_square_front,
        back_masked_cover,
        reel_metallic_flange,
        reel_splined_hub,
        reel_dark_core,
        reel_pilot_chrome,
        reel_clamp_accent,
        tape_pack_left,
        tape_pack_right,
        guide_roller,
        idler_gear_side,
        idler_gear_center,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn cassette_meshes_respect_u16_limits_and_sealed_bounds() {
        let c = build_complete_cassette();
        let all: [(&str, &MeshData); 24] = [
            ("internal_skeleton", &c.internal_skeleton),
            ("internal_fasteners", &c.internal_fasteners),
            ("internal_dark", &c.internal_dark),
            ("internal_pins_chrome", &c.internal_pins_chrome),
            ("copper_brass", &c.copper_brass),
            ("pressure_pad_felt", &c.pressure_pad_felt),
            ("tape_ribbon_path", &c.tape_ribbon_path),
            ("shell_rear_crystal", &c.shell_rear_crystal),
            ("shell_front_crystal", &c.shell_front_crystal),
            ("cream_accents", &c.cream_accents),
            ("front_dark_recesses", &c.front_dark_recesses),
            ("front_screws_chrome", &c.front_screws_chrome),
            ("front_accent_pips", &c.front_accent_pips),
            ("cover_square_front", &c.cover_square_front),
            ("back_masked_cover", &c.back_masked_cover),
            ("reel_metallic_flange", &c.reel_metallic_flange),
            ("reel_splined_hub", &c.reel_splined_hub),
            ("reel_dark_core", &c.reel_dark_core),
            ("reel_pilot_chrome", &c.reel_pilot_chrome),
            ("reel_clamp_accent", &c.reel_clamp_accent),
            ("tape_pack_left", &c.tape_pack_left),
            ("tape_pack_right", &c.tape_pack_right),
            ("guide_roller", &c.guide_roller),
            ("idler_gear_side", &c.idler_gear_side),
        ];

        for (name, mesh) in all {
            assert!(!mesh.vertices.is_empty(), "{name} has 0 vertices");
            assert!(!mesh.indices.is_empty(), "{name} has 0 indices");
            assert_eq!(mesh.indices.len() % 3, 0, "{name} indices not multiple of 3");
            assert!(
                mesh.vertices.len() < u16::MAX as usize,
                "{name} exceeded u16 vertex limit: {}",
                mesh.vertices.len()
            );
            for &idx in &mesh.indices {
                assert!(
                    (idx as usize) < mesh.vertices.len(),
                    "{name} index out of bounds: {idx} >= {}",
                    mesh.vertices.len()
                );
            }
        }

        // Verify front covers stay locked at exact [-40.25..-2.25] & [+2.25..+40.25] x [-16.80..+21.20] mm
        let mut min_x = f32::MAX;
        let mut max_x = f32::MIN;
        let mut min_y = f32::MAX;
        let mut max_y = f32::MIN;
        for v in &c.cover_square_front.vertices {
            min_x = min_x.min(v.pos[0] / MM);
            max_x = max_x.max(v.pos[0] / MM);
            min_y = min_y.min(v.pos[1] / MM);
            max_y = max_y.max(v.pos[1] / MM);
        }
        assert!((min_x - (-40.25)).abs() < 0.02);
        assert!((max_x - 40.25).abs() < 0.02);
        assert!((min_y - (-16.80)).abs() < 0.02);
        assert!((max_y - 21.20).abs() < 0.02);
    }

    #[test]
    fn carriers_wgsl_compiles_cleanly_in_wgpu() {
        let instance = wgpu::Instance::default();
        let Some(adapter) = pollster::block_on(instance.request_adapter(&wgpu::RequestAdapterOptions::default())) else {
            return;
        };
        let Ok((device, _queue)) = pollster::block_on(adapter.request_device(&wgpu::DeviceDescriptor::default(), None)) else {
            return;
        };
        let _shader = device.create_shader_module(wgpu::ShaderModuleDescriptor {
            label: Some("test-carriers-wgsl"),
            source: wgpu::ShaderSource::Wgsl(include_str!("carriers.wgsl").into()),
        });
    }

    #[test]
    #[ignore]
    fn render_cassette_dx12_verification_previews() {
        use crate::l2::gpu::GpuContext;
        use crate::l3::scene::{CarrierMode, L3Scene};

        let out_dir = std::env::var("CASS_PREVIEW_DIR").unwrap_or_else(|_| std::env::temp_dir().to_string_lossy().into_owned());
        std::fs::create_dir_all(&out_dir).unwrap();

        let gpu = GpuContext::new_dx12().expect("DX12 init");
        let w = 1280u32;
        let h = 900u32;
        let fmt = wgpu::TextureFormat::Bgra8Unorm;
        let tex = gpu.create_offscreen_texture(w, h, fmt);
        let view = tex.create_view(&Default::default());

        let mut scene = L3Scene::new(&gpu, fmt, w, h);
        scene.mode = CarrierMode::Cassette;
        scene.card_world_pos = [0.0, 0.0];
        scene.card_world_size = [2.80, 2.95];
        scene.zoom.value = 4.55;
        scene.zoom.target = 4.55;

        let save_view = |scene: &mut L3Scene, file_name: &str| {
            scene.render(&gpu, &view, w, h, 0.016);
            let bgra = gpu.readback_texture(&tex, w, h);
            let mut rgba = vec![0u8; bgra.len()];
            for (src, dst) in bgra.chunks_exact(4).zip(rgba.chunks_exact_mut(4)) {
                dst[0] = src[2];
                dst[1] = src[1];
                dst[2] = src[0];
                dst[3] = 255;
            }
            let path = std::path::Path::new(&out_dir).join(file_name);
            image::save_buffer(&path, &rgba, w, h, image::ColorType::Rgba8).unwrap();
        };

        // 1) Monochrome Cool Light-Gray Cover (LIVING THINGS archetype) - Front View
        let mut art_gray = vec![0u8; 256 * 256 * 4];
        for y in 0..256u32 {
            for x in 0..256u32 {
                let idx = ((y * 256 + x) * 4) as usize;
                let dx = x as f32 - 128.0;
                let dy = y as f32 - 148.0;
                let r = (dx * dx + dy * dy).sqrt();
                if r < 62.0 {
                    art_gray[idx] = 24;
                    art_gray[idx + 1] = 24;
                    art_gray[idx + 2] = 25;
                } else {
                    art_gray[idx] = 198;
                    art_gray[idx + 1] = 201;
                    art_gray[idx + 2] = 204;
                }
                art_gray[idx + 3] = 255;
            }
        }
        scene.set_artwork_rgba(&gpu, &art_gray, 256, 256);
        scene.rot_x.value = 0.03;
        scene.rot_x.target = 0.03;
        scene.rot_y.value = -0.04;
        scene.rot_y.target = -0.04;
        save_view(&mut scene, "preview_1_monochrome_front.png");

        // 2) Dark Black + Local Crimson Circles Cover (Blurryface archetype) - Front View
        let mut art_dark = vec![0u8; 256 * 256 * 4];
        for y in 0..256u32 {
            for x in 0..256u32 {
                let idx = ((y * 256 + x) * 4) as usize;
                let mut rgb = [8u8, 8, 10];
                for (gx, gy, is_red) in [
                    (72.0f32, 72.0f32, false),
                    (128.0, 72.0, false),
                    (184.0, 72.0, true),
                    (72.0, 128.0, false),
                    (128.0, 128.0, false),
                    (184.0, 128.0, false),
                    (72.0, 184.0, false),
                    (128.0, 184.0, true),
                    (184.0, 184.0, false),
                ] {
                    let d = ((x as f32 - gx).powi(2) + (y as f32 - gy).powi(2)).sqrt();
                    if d < 22.0 {
                        if is_red {
                            rgb = [196, 26, 24];
                        } else if ((x + y) / 4) % 2 == 0 {
                            rgb = [228, 228, 232];
                        }
                    }
                }
                art_dark[idx] = rgb[0];
                art_dark[idx + 1] = rgb[1];
                art_dark[idx + 2] = rgb[2];
                art_dark[idx + 3] = 255;
            }
        }
        scene.set_artwork_rgba(&gpu, &art_dark, 256, 256);
        scene.rot_x.value = 0.0;
        scene.rot_x.target = 0.0;
        scene.rot_y.value = 0.0;
        scene.rot_y.target = 0.0;
        save_view(&mut scene, "preview_2_dark_accent_front.png");

        // 3) 3D Bottom-Tilted Oblique Inspection View (verifies 100% sealed bottom, side grip knurling & 3D relief!)
        scene.rot_x.value = -0.48;
        scene.rot_x.target = -0.48;
        scene.rot_y.value = 0.34;
        scene.rot_y.target = 0.34;
        save_view(&mut scene, "preview_3_sealed_bottom_3d.png");
    }
}
