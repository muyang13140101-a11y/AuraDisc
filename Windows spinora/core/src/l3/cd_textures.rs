use std::f32::consts::PI;

#[derive(Clone, Debug)]
pub struct CdInlayMetadata {
    pub title: String,
    pub artist: String,
    pub album: String,
    pub lyrics_line1: String,
    pub lyrics_line2: String,
    pub vibrant_rgb: [u8; 3],
    pub dark_muted_rgb: [u8; 3],
}

impl Default for CdInlayMetadata {
    fn default() -> Self {
        Self {
            title: "HARDER, BETTER, FASTER, STRONGER".to_string(),
            artist: "DAFT PUNK".to_string(),
            album: "DISCOVERY".to_string(),
            lyrics_line1: "Work it harder, make it better".to_string(),
            lyrics_line2: "Do it faster, makes us stronger".to_string(),
            vibrant_rgb: [124, 92, 252],
            dark_muted_rgb: [32, 42, 74],
        }
    }
}

/// 1:1 port of `createRadialRainbowTexture()` (`src/cdModel.js` lines 281-328)
/// 78% bright silver base + 22% low-saturation 8-sector cosine rainbow spectrum + concentric micro-track modulation
pub fn create_radial_rainbow_texture(size: usize) -> Vec<u8> {
    let mut rgba = vec![0u8; size * size * 4];
    let cx = size as f32 * 0.5;
    let cy = size as f32 * 0.5;

    for y in 0..size {
        for x in 0..size {
            let dx = x as f32 - cx;
            let dy = y as f32 - cy;
            let dist = (dx * dx + dy * dy).sqrt();
            let angle = dy.atan2(dx);

            let phase = angle * 2.0 + (dist / size as f32) * 2.2;
            let r_spec = 0.5 + 0.5 * (phase + 0.0).cos();
            let g_spec = 0.5 + 0.5 * (phase + 2.094).cos();
            let b_spec = 0.5 + 0.5 * (phase + 4.188).cos();

            let track_pattern = 0.94 + 0.06 * (dist * 2.8).sin();

            let r = ((212.0 * 0.78 + r_spec * 255.0 * 0.22) * track_pattern).clamp(0.0, 255.0) as u8;
            let g = ((218.0 * 0.78 + g_spec * 255.0 * 0.22) * track_pattern).clamp(0.0, 255.0) as u8;
            let b = ((226.0 * 0.78 + b_spec * 255.0 * 0.22) * track_pattern).clamp(0.0, 255.0) as u8;

            let idx = (y * size + x) * 4;
            rgba[idx] = r;
            rgba[idx + 1] = g;
            rgba[idx + 2] = b;
            rgba[idx + 3] = 255;
        }
    }
    rgba
}

/// 1:1 port of `generateBarcodePattern(seedStr)` (`src/cdModel.js` lines 1951-1966)
pub fn generate_barcode_pattern(seed_str: &str) -> Vec<(bool, usize)> {
    let mut hash: i32 = 2166136261u32 as i32;
    for ch in seed_str.encode_utf16() {
        hash ^= ch as i32;
        hash = hash.wrapping_mul(16777619);
    }
    let mut bars = Vec::with_capacity(45);
    for i in 0..42 {
        let bits = (hash as u32 >> (i % 24)) & 7;
        let is_bar = i % 2 == 0;
        let width = ((bits % 3) + 1) as usize;
        bars.push((is_bar, width));
    }
    bars.push((true, 1));
    bars.push((false, 1));
    bars.push((true, 1));
    bars
}

/// Dynamic album-adaptive CD back inlay texture (light ivory, cool pearl, rich cover-tinted velvet, or obsidian gold)
/// with 100% dynamic track/album/artist metadata, catalog number, matrix code, and EAN-13 barcode.
pub fn create_cd_back_inlay_texture(
    size: usize,
    meta: &CdInlayMetadata,
    cover_rgba: Option<(&[u8], u32, u32)>,
) -> Vec<u8> {
    let mut canvas = vec![0u8; size * size * 4];
    let [vr, vg, vb] = meta.vibrant_rgb;
    let [mr, mg, mb] = meta.dark_muted_rgb;
    let scale = size as f32 / 1024.0;
    let s = |v: usize| -> usize { ((v as f32) * scale).round() as usize };

    // Compute deterministic seed from current track + artist + album so every record has unique edition details
    let seed_str = format!("{}|{}|{}", meta.title, meta.artist, meta.album);
    let mut hash: u32 = 2166136261u32;
    for b in seed_str.bytes() {
        hash ^= b as u32;
        hash = hash.wrapping_mul(16777619);
    }

    // Decide rich adaptive theme (4 distinct editorial back-cover themes based on cover palette & luminance!)
    let cov_luma = (0.299 * vr as f32 + 0.587 * vg as f32 + 0.114 * vb as f32) / 255.0;
    let cov_max = vr.max(vg).max(vb) as f32;
    let cov_min = vr.min(vg).min(vb) as f32;
    let cov_sat = if cov_max > 1.0 { (cov_max - cov_min) / cov_max } else { 0.0 };

    // Theme 0: Warm Ivory Editorial (light), Theme 1: Cool Pearl Gallery (light),
    // Theme 2: Rich Cover-Tinted Velvet (colored deep), Theme 3: Obsidian Gold (dark monochrome)
    let theme_mode: u32 = if cov_luma > 0.56 {
        if vr >= vb { 0 } else { 1 }
    } else if cov_sat > 0.18 {
        2
    } else if (hash & 1) == 0 {
        0 // Even neutral covers alternate cleanly with Ivory light editorial so backs aren't all black!
    } else {
        3
    };
    let is_light = theme_mode == 0 || theme_mode == 1;

    let (base_top, base_bot) = match theme_mode {
        0 => (
            // Warm Archival Ivory tinted subtly with cover hue
            [
                242.0 * 0.88 + vr as f32 * 0.12,
                236.0 * 0.88 + vg as f32 * 0.12,
                225.0 * 0.88 + vb as f32 * 0.12,
            ],
            [
                226.0 * 0.84 + mr as f32 * 0.16,
                218.0 * 0.84 + mg as f32 * 0.16,
                205.0 * 0.84 + mb as f32 * 0.16,
            ],
        ),
        1 => (
            // Cool Silver Pearl Gallery
            [
                234.0 * 0.86 + vr as f32 * 0.14,
                240.0 * 0.86 + vg as f32 * 0.14,
                248.0 * 0.86 + vb as f32 * 0.14,
            ],
            [
                210.0 * 0.82 + mr as f32 * 0.18,
                220.0 * 0.82 + mg as f32 * 0.18,
                234.0 * 0.82 + mb as f32 * 0.18,
            ],
        ),
        2 => (
            // Rich Cover-Tinted Velvet (vividly tinted to album color, NOT generic black!)
            [
                (vr as f32 * 0.52 + mr as f32 * 0.48).clamp(28.0, 150.0),
                (vg as f32 * 0.52 + mg as f32 * 0.48).clamp(28.0, 150.0),
                (vb as f32 * 0.52 + mb as f32 * 0.48).clamp(32.0, 165.0),
            ],
            [
                (mr as f32 * 0.72 + 12.0).clamp(18.0, 96.0),
                (mg as f32 * 0.72 + 12.0).clamp(18.0, 96.0),
                (mb as f32 * 0.72 + 16.0).clamp(22.0, 110.0),
            ],
        ),
        _ => (
            // Obsidian Gold Collector
            [28.0 + mr as f32 * 0.16, 30.0 + mg as f32 * 0.16, 36.0 + mb as f32 * 0.16],
            [14.0, 15.0, 20.0],
        ),
    };

    // 1. Base editorial paper / velvet wash + subtle album art ghosting
    for y in 0..size {
        let ny = y as f32 / size as f32;
        for x in 0..size {
            let nx = x as f32 / size as f32;
            let idx = (y * size + x) * 4;

            let diag = (nx * 0.45 + ny * 0.55).clamp(0.0, 1.0);
            let mut r = base_top[0] * (1.0 - diag) + base_bot[0] * diag;
            let mut g = base_top[1] * (1.0 - diag) + base_bot[1] * diag;
            let mut b = base_top[2] * (1.0 - diag) + base_bot[2] * diag;

            if let Some((cov, cw, ch)) = cover_rgba {
                if cw > 0 && ch > 0 && cov.len() >= (cw * ch * 4) as usize {
                    let sx = ((nx * cw as f32) as u32).min(cw - 1);
                    let sy = ((ny * ch as f32) as u32).min(ch - 1);
                    let c_idx = ((sy * cw + sx) * 4) as usize;
                    let art_mix = if is_light { 0.14 } else { 0.24 };
                    r = r * (1.0 - art_mix) + cov[c_idx] as f32 * art_mix;
                    g = g * (1.0 - art_mix) + cov[c_idx + 1] as f32 * art_mix;
                    b = b * (1.0 - art_mix) + cov[c_idx + 2] as f32 * art_mix;
                }
            }

            let dist = ((nx - 0.5).powi(2) + (ny - 0.48).powi(2)).sqrt();
            let vig = ((dist - 0.24) / 0.58).clamp(0.0, 1.0) * (if is_light { 0.14 } else { 0.34 });
            let vig_target = if is_light { 165.0 } else { 8.0 };
            r = r * (1.0 - vig) + vig_target * vig;
            g = g * (1.0 - vig) + vig_target * vig;
            b = b * (1.0 - vig) + vig_target * vig;

            canvas[idx] = r.clamp(0.0, 255.0) as u8;
            canvas[idx + 1] = g.clamp(0.0, 255.0) as u8;
            canvas[idx + 2] = b.clamp(0.0, 255.0) as u8;
            canvas[idx + 3] = 255;
        }
    }

    // Contrast-safe ink palette matched to light vs dark theme
    let ink_primary: [u8; 4] = if is_light { [24, 26, 34, 248] } else { [248, 250, 255, 248] };
    let ink_secondary: [u8; 4] = if is_light { [64, 70, 84, 218] } else { [214, 224, 240, 216] };
    let ink_muted: [u8; 4] = if is_light { [98, 104, 118, 185] } else { [180, 192, 214, 170] };
    let ink_accent: [u8; 4] = if is_light {
        [
            ((vr as f32) * 0.55).clamp(24.0, 155.0) as u8,
            ((vg as f32) * 0.55).clamp(24.0, 145.0) as u8,
            ((vb as f32) * 0.55).clamp(28.0, 165.0) as u8,
            240,
        ]
    } else {
        [
            ((vr as f32) * 0.65 + 90.0).clamp(130.0, 255.0) as u8,
            ((vg as f32) * 0.65 + 90.0).clamp(130.0, 255.0) as u8,
            ((vb as f32) * 0.65 + 90.0).clamp(130.0, 255.0) as u8,
            242,
        ]
    };
    let line_col: [u8; 4] = if is_light { [30, 34, 46, 52] } else { [255, 255, 255, 58] };
    let spine_shade: [u8; 4] = if is_light { [32, 36, 48, 34] } else { [0, 0, 0, 96] };

    // 2. Left & right spine ribbons + top accent bar
    let spine_w = s(56).max(8);
    fill_rect_alpha(&mut canvas, size, 0, 0, spine_w, size, spine_shade);
    fill_rect_alpha(&mut canvas, size, size - spine_w, 0, spine_w, size, spine_shade);
    fill_rect_alpha(&mut canvas, size, spine_w, 0, s(2).max(1), size, line_col);
    fill_rect_alpha(&mut canvas, size, size - spine_w, 0, s(2).max(1), size, line_col);
    fill_rect_alpha(&mut canvas, size, spine_w, 0, size - spine_w * 2, s(6).max(2), ink_accent);

    // 3. Top Dynamic Edition & Format Badges
    let edition_tags = [
        ("LIMITED PRESSING", "STEREO EDITION"),
        ("ARCHIVAL MASTER", "DIRECT TRANSFER"),
        ("STUDIO EDITION", "LOSSLESS AUDIO"),
        ("COLLECTOR DISC", "DIGITAL MASTER"),
    ];
    let (badge_l1, badge_l2) = edition_tags[(hash as usize) % edition_tags.len()];
    stroke_rect_alpha(&mut canvas, size, s(96), s(62), s(232), s(66), s(2).max(1), ink_muted);
    draw_bitmap_text(&mut canvas, size, s(112), s(74), badge_l1, s(2).max(1), ink_primary);
    draw_bitmap_text(&mut canvas, size, s(112), s(100), badge_l2, s(2).max(1), ink_secondary);

    let cat_num = format!("AD-{:02}-{:04}", (hash % 89) + 10, (hash >> 8) % 9000 + 1000);
    let badge_r_fill = if is_light { [ink_accent[0], ink_accent[1], ink_accent[2], 26] } else { [212, 175, 55, 42] };
    let badge_r_stroke = if is_light { ink_accent } else { [238, 205, 102, 200] };
    let badge_r_text = if is_light { ink_accent } else { [248, 224, 142, 245] };
    fill_rect_alpha(&mut canvas, size, s(744), s(62), s(184), s(66), badge_r_fill);
    stroke_rect_alpha(&mut canvas, size, s(744), s(62), s(184), s(66), s(2).max(1), badge_r_stroke);
    draw_bitmap_text(&mut canvas, size, s(760), s(74), "CATALOG NO.", s(2).max(1), badge_r_text);
    draw_bitmap_text(&mut canvas, size, s(760), s(100), &cat_num, s(2).max(1), badge_r_text);

    // 4. Header: Dynamic Album Name + Track Title + Artist
    let clean_album = ascii_fallback(&meta.album, "AURADISC EDITION").to_uppercase();
    let clean_title = ascii_fallback(&meta.title, "UNTITLED TRACK").to_uppercase();
    let clean_artist = ascii_fallback(&meta.artist, "FEATURED ARTIST").to_uppercase();
    let album_header = format!("ALBUM // {}", clean_album);
    draw_bitmap_text(&mut canvas, size, s(96), s(162), &album_header, s(2).max(1), ink_accent);
    draw_bitmap_text(&mut canvas, size, s(96), s(204), &clean_title, s(4).max(2), ink_primary);
    draw_bitmap_text(&mut canvas, size, s(96), s(268), &clean_artist, s(3).max(1), ink_secondary);

    // 5. Divider lines (y = 338 & y = 755)
    fill_rect_alpha(&mut canvas, size, s(96), s(338), size - s(192), s(2).max(1), line_col);
    fill_rect_alpha(&mut canvas, size, s(96), s(755), size - s(192), s(2).max(1), line_col);

    // 6. Center Acoustic Concentric Rings + Dynamic Lyrics / Track Info
    let cx = size as f32 * 0.5;
    let cy = s(540) as f32;
    for &r in &[165.0f32, 130.0, 95.0] {
        stroke_circle_alpha(&mut canvas, size, cx, cy, r * scale, (1.5 * scale).max(1.0), line_col);
    }
    fill_rect_alpha(&mut canvas, size, s(512 - 24), s(540), s(48), s(2).max(1), ink_accent);
    fill_rect_alpha(&mut canvas, size, s(512), s(540 - 24), s(2).max(1), s(48), ink_accent);

    let q1 = ascii_fallback(&meta.lyrics_line1, &clean_title).to_uppercase();
    let q2 = ascii_fallback(&meta.lyrics_line2, &clean_album).to_uppercase();
    draw_bitmap_text_centered(&mut canvas, size, s(512), s(486), &format!("\"{}\"", q1), s(2).max(1), ink_primary);
    draw_bitmap_text_centered(&mut canvas, size, s(512), s(528), &q2, s(2).max(1), ink_secondary);

    let matrix_line = format!("MATRIX: {} * PRESSING #{:03}", cat_num, (hash >> 16) % 900 + 100);
    let spec_line = format!("ARTIST: {} * ALBUM: {}", clean_artist, clean_album);
    draw_bitmap_text_centered(&mut canvas, size, s(512), s(668), &spec_line, s(2).max(1), ink_secondary);
    draw_bitmap_text_centered(&mut canvas, size, s(512), s(702), &matrix_line, s(2).max(1), ink_muted);

    // 7. Bottom Left Dynamic Copyright & Press Badges + Bottom Right Unique EAN-13 Barcode
    let copy_line = format!("(P) & (C) {} / AURADISC", clean_artist);
    draw_bitmap_text(&mut canvas, size, s(96), s(790), &copy_line, s(2).max(1), ink_secondary);
    draw_bitmap_text(&mut canvas, size, s(96), s(822), &format!("EDITION {} * ALL RIGHTS RESERVED.", cat_num), s(2).max(1), ink_muted);
    let theme_badge = match theme_mode {
        0 => "[ IVORY ARCHIVE ]  [ HI-RES ]  [ 3D DISC ]",
        1 => "[ PEARL GALLERY ]  [ HI-RES ]  [ 3D DISC ]",
        2 => "[ VELVET EDITION ]  [ HI-RES ]  [ 3D DISC ]",
        _ => "[ OBSIDIAN GOLD ]  [ HI-RES ]  [ 3D DISC ]",
    };
    draw_bitmap_text(&mut canvas, size, s(96), s(874), theme_badge, s(2).max(1), ink_accent);

    let (bx, by, bw, bh) = (s(688), s(782), s(240), s(128));
    fill_rect_alpha(&mut canvas, size, bx, by, bw, bh, [248, 249, 252, 248]);
    let bars = generate_barcode_pattern(&seed_str);
    let mut cur_x = bx + s(18);
    let max_bar_x = bx + bw - s(18);
    let unit_w = s(2).max(1);
    for (is_bar, w) in bars {
        let bar_w = w * unit_w;
        if cur_x + bar_w > max_bar_x {
            break;
        }
        if is_bar {
            fill_rect_alpha(&mut canvas, size, cur_x, by + s(16), bar_w, bh - s(42), [17, 19, 24, 255]);
        }
        cur_x += bar_w;
    }
    let ean_str = format!(
        "{} {:06} {:06}",
        (hash % 9) + 1,
        (hash.wrapping_mul(2654435761) >> 10) % 1_000_000,
        (hash.wrapping_mul(1597334677) >> 10) % 1_000_000
    );
    draw_bitmap_text_centered(&mut canvas, size, bx + bw / 2, by + bh - s(22), &ean_str, s(2).max(1), [20, 22, 28, 240]);

    canvas
}

/// Dynamic cover-colored CD Jewel Case Left Spine texture (horizontal `width x height`, mapped top-to-bottom on `-X` spine).
/// Displays the dynamic album color gradient, end accent caps, and full Unicode/CJK-capable Album Name + Artist!
pub fn create_cd_spine_texture(width: usize, height: usize, meta: &CdInlayMetadata) -> Vec<u8> {
    let mut canvas = vec![0u8; width * height * 4];
    let [vr, vg, vb] = meta.vibrant_rgb;
    let [mr, mg, mb] = meta.dark_muted_rgb;

    // Rich cover-derived spine color (deep saturated blend of vibrant + dark_muted)
    let base_l = [
        (vr as f32 * 0.56 + mr as f32 * 0.44).clamp(24.0, 232.0),
        (vg as f32 * 0.56 + mg as f32 * 0.44).clamp(24.0, 232.0),
        (vb as f32 * 0.56 + mb as f32 * 0.44).clamp(28.0, 236.0),
    ];
    let base_r = [
        (mr as f32 * 0.68 + vr as f32 * 0.32).clamp(18.0, 212.0),
        (mg as f32 * 0.68 + vg as f32 * 0.32).clamp(18.0, 212.0),
        (mb as f32 * 0.68 + vb as f32 * 0.32).clamp(22.0, 218.0),
    ];

    for y in 0..height {
        let ny = y as f32 / height.max(1) as f32;
        // Subtle cylindrical bevel shading across spine thickness
        let bevel = 0.88 + 0.14 * (1.0 - (ny * 2.0 - 1.0).powi(2));
        for x in 0..width {
            let nx = x as f32 / width.max(1) as f32;
            let r = (base_l[0] * (1.0 - nx) + base_r[0] * nx) * bevel;
            let g = (base_l[1] * (1.0 - nx) + base_r[1] * nx) * bevel;
            let b = (base_l[2] * (1.0 - nx) + base_r[2] * nx) * bevel;
            let idx = (y * width + x) * 4;
            canvas[idx] = r.clamp(0.0, 255.0) as u8;
            canvas[idx + 1] = g.clamp(0.0, 255.0) as u8;
            canvas[idx + 2] = b.clamp(0.0, 255.0) as u8;
            canvas[idx + 3] = 255;
        }
    }

    // Compute luminance for contrast-safe typography
    let avg_luma = (0.299 * (base_l[0] + base_r[0]) * 0.5
        + 0.587 * (base_l[1] + base_r[1]) * 0.5
        + 0.114 * (base_l[2] + base_r[2]) * 0.5)
        / 255.0;
    let is_light_bg = avg_luma > 0.56;
    let ink_rgb: [u8; 3] = if is_light_bg { [20, 22, 28] } else { [248, 250, 255] };
    let accent_bar: [u8; 4] = if is_light_bg {
        [
            (vr as f32 * 0.55).clamp(18.0, 140.0) as u8,
            (vg as f32 * 0.55).clamp(18.0, 140.0) as u8,
            (vb as f32 * 0.55).clamp(22.0, 150.0) as u8,
            230,
        ]
    } else {
        [
            (vr as f32 * 0.65 + 90.0).clamp(130.0, 255.0) as u8,
            (vg as f32 * 0.65 + 90.0).clamp(130.0, 255.0) as u8,
            (vb as f32 * 0.65 + 90.0).clamp(130.0, 255.0) as u8,
            235,
        ]
    };

    // Accent end-caps & sleek edge hairline stripes
    let cap_w = (width / 32).max(12);
    fill_rect_alpha_wh(&mut canvas, width, height, 0, 0, cap_w, height, accent_bar);
    fill_rect_alpha_wh(&mut canvas, width, height, width - cap_w, 0, cap_w, height, accent_bar);
    let edge_line = [ink_rgb[0], ink_rgb[1], ink_rgb[2], 70];
    fill_rect_alpha_wh(&mut canvas, width, height, cap_w + 10, 4, width.saturating_sub(cap_w * 2 + 20), 2, edge_line);
    fill_rect_alpha_wh(
        &mut canvas,
        width,
        height,
        cap_w + 10,
        height.saturating_sub(6),
        width.saturating_sub(cap_w * 2 + 20),
        2,
        edge_line,
    );

    // Compose spine label: prefer Album Name (with Artist if concise), fallback to Title
    let album_clean = meta.album.trim();
    let artist_clean = meta.artist.trim();
    let title_clean = meta.title.trim();
    let main_name = if !album_clean.is_empty() {
        album_clean
    } else if !title_clean.is_empty() {
        title_clean
    } else {
        "SPINORA EDITION"
    };
    let spine_label = if !artist_clean.is_empty() && !main_name.eq_ignore_ascii_case(artist_clean) {
        format!("{}   ·   {}", main_name, artist_clean)
    } else {
        main_name.to_string()
    };

    if !draw_gdi_spine_text(&mut canvas, width, height, &spine_label, ink_rgb) {
        // Pure-Rust ASCII bitmap fallback
        let ascii = ascii_fallback(&spine_label, "SPINORA EDITION").to_uppercase();
        let scale = (height / 18).max(2);
        let char_adv = 6 * scale;
        let text_w = ascii.chars().count() * char_adv;
        let sx = width.saturating_sub(text_w) / 2;
        let sy = height.saturating_sub(7 * scale) / 2;
        draw_bitmap_text_wh(
            &mut canvas,
            width,
            height,
            sx,
            sy,
            &ascii,
            scale,
            [ink_rgb[0], ink_rgb[1], ink_rgb[2], 245],
        );
    }

    canvas
}

fn fill_rect_alpha_wh(
    buf: &mut [u8],
    width: usize,
    height: usize,
    x0: usize,
    y0: usize,
    w: usize,
    h: usize,
    c: [u8; 4],
) {
    let a = c[3] as f32 / 255.0;
    for y in y0..(y0 + h).min(height) {
        for x in x0..(x0 + w).min(width) {
            let idx = (y * width + x) * 4;
            buf[idx] = (buf[idx] as f32 * (1.0 - a) + c[0] as f32 * a) as u8;
            buf[idx + 1] = (buf[idx + 1] as f32 * (1.0 - a) + c[1] as f32 * a) as u8;
            buf[idx + 2] = (buf[idx + 2] as f32 * (1.0 - a) + c[2] as f32 * a) as u8;
            buf[idx + 3] = 255;
        }
    }
}

fn draw_bitmap_text_wh(
    buf: &mut [u8],
    width: usize,
    height: usize,
    x: usize,
    y: usize,
    text: &str,
    scale: usize,
    color: [u8; 4],
) {
    let mut cur_x = x;
    let advance = 6 * scale;
    for ch in text.chars() {
        if cur_x + 5 * scale >= width {
            break;
        }
        let rows = glyph_5x7(ch);
        for (ry, row_bits) in rows.iter().enumerate() {
            for rx in 0..5usize {
                if (row_bits >> (4 - rx)) & 1 == 1 {
                    fill_rect_alpha_wh(buf, width, height, cur_x + rx * scale, y + ry * scale, scale, scale, color);
                }
            }
        }
        cur_x += advance;
    }
}

/// Renders crisp antialiased Unicode/CJK + Latin text centered onto the RGBA canvas using Win32 GDI.
fn draw_gdi_spine_text(
    canvas: &mut [u8],
    width: usize,
    height: usize,
    text: &str,
    ink_rgb: [u8; 3],
) -> bool {
    use windows::Win32::Foundation::SIZE;
    use windows::Win32::Graphics::Gdi::{
        ANTIALIASED_QUALITY, BI_RGB, BITMAPINFO, BITMAPINFOHEADER, CLIP_DEFAULT_PRECIS,
        CreateCompatibleDC, CreateDIBSection, CreateFontW, DEFAULT_CHARSET, DIB_RGB_COLORS,
        DeleteDC, DeleteObject, FF_SWISS, FW_BOLD, GetTextExtentPoint32W, OUT_TT_PRECIS,
        SelectObject, SetBkMode, SetTextColor, TRANSPARENT, TextOutW,
    };

    let wide: Vec<u16> = text.encode_utf16().collect();
    if wide.is_empty() {
        return false;
    }

    unsafe {
        let hdc = CreateCompatibleDC(None);
        if hdc.is_invalid() {
            return false;
        }

        let bmi = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: std::mem::size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: width as i32,
                biHeight: -(height as i32), // top-down DIB
                biPlanes: 1,
                biBitCount: 32,
                biCompression: BI_RGB.0,
                ..Default::default()
            },
            ..Default::default()
        };

        let mut bits: *mut std::ffi::c_void = std::ptr::null_mut();
        let Ok(hbmp) = CreateDIBSection(hdc, &bmi, DIB_RGB_COLORS, &mut bits, None, 0) else {
            let _ = DeleteDC(hdc);
            return false;
        };
        if bits.is_null() {
            let _ = DeleteObject(hbmp);
            let _ = DeleteDC(hdc);
            return false;
        }

        let old_bmp = SelectObject(hdc, hbmp);
        let px_count = width * height;
        let dib_slice = std::slice::from_raw_parts_mut(bits as *mut u8, px_count * 4);
        dib_slice.fill(0);

        let face_w: Vec<u16> = "Microsoft YaHei UI\0".encode_utf16().collect();
        let max_text_w = ((width as f32) * 0.82) as i32;
        let mut font_h = ((height as f32) * 0.56).round() as i32;
        let mut chosen_font = windows::Win32::Graphics::Gdi::HFONT::default();
        let mut text_sz = SIZE::default();

        for _ in 0..6 {
            let hfont = CreateFontW(
                -font_h,
                0,
                0,
                0,
                FW_BOLD.0 as i32,
                0,
                0,
                0,
                DEFAULT_CHARSET.0 as u32,
                OUT_TT_PRECIS.0 as u32,
                CLIP_DEFAULT_PRECIS.0 as u32,
                ANTIALIASED_QUALITY.0 as u32,
                FF_SWISS.0 as u32,
                windows::core::PCWSTR(face_w.as_ptr()),
            );
            if hfont.is_invalid() {
                break;
            }
            let old_f = SelectObject(hdc, hfont);
            let mut sz = SIZE::default();
            let _ = GetTextExtentPoint32W(hdc, &wide, &mut sz);
            SelectObject(hdc, old_f);
            if !chosen_font.is_invalid() {
                let _ = DeleteObject(chosen_font);
            }
            chosen_font = hfont;
            text_sz = sz;
            if sz.cx <= max_text_w || font_h <= 16 {
                break;
            }
            font_h = ((font_h as f32) * (max_text_w as f32 / sz.cx.max(1) as f32) * 0.94)
                .floor()
                .max(16.0) as i32;
        }

        let mut ok = false;
        if !chosen_font.is_invalid() {
            let old_f = SelectObject(hdc, chosen_font);
            SetBkMode(hdc, TRANSPARENT);
            // Render white mask onto black DIB so we get clean antialiased coverage alpha!
            SetTextColor(hdc, windows::Win32::Foundation::COLORREF(0x00FFFFFF));
            let tx = ((width as i32 - text_sz.cx) / 2).max(16);
            let ty = ((height as i32 - text_sz.cy) / 2).max(2);
            if TextOutW(hdc, tx, ty, &wide).as_bool() {
                for i in 0..px_count {
                    let cov = dib_slice[i * 4 + 1] as f32 / 255.0; // green channel = antialiased mask
                    if cov > 0.01 {
                        let a = (cov * 0.96).min(1.0);
                        let c_idx = i * 4;
                        canvas[c_idx] = (canvas[c_idx] as f32 * (1.0 - a) + ink_rgb[0] as f32 * a) as u8;
                        canvas[c_idx + 1] = (canvas[c_idx + 1] as f32 * (1.0 - a) + ink_rgb[1] as f32 * a) as u8;
                        canvas[c_idx + 2] = (canvas[c_idx + 2] as f32 * (1.0 - a) + ink_rgb[2] as f32 * a) as u8;
                    }
                }
                ok = true;
            }
            SelectObject(hdc, old_f);
            let _ = DeleteObject(chosen_font);
        }

        SelectObject(hdc, old_bmp);
        let _ = DeleteObject(hbmp);
        let _ = DeleteDC(hdc);
        ok
    }
}

/// 1:1 port of `createLaserEngravingTexture(text)` (`src/cdModel.js` lines 178-218)
/// Renders radial engraved characters along r = 430/1024 with ice-blue glow (`#80bfff`)
pub fn create_laser_engraving_texture(size: usize, custom_text: &str) -> Vec<u8> {
    let mut rgba = vec![0u8; size * size * 4];
    let display = if custom_text.trim().is_empty() {
        "MASTER AUDIOPHILE * 96KHZ/24BIT * SPECIAL EDITION".to_string()
    } else {
        ascii_fallback(custom_text, "MASTER AUDIOPHILE * 96KHZ/24BIT").to_uppercase()
    };

    let chars: Vec<char> = display.chars().collect();
    let cx = size as f32 * 0.5;
    let cy = size as f32 * 0.5;
    let radius = size as f32 * (430.0 / 1024.0);
    let total_angle = PI * 1.55;
    let start_angle = -PI * 0.775;
    let step = total_angle / (chars.len().max(1) as f32);
    let glyph_scale = ((size as f32) / 256.0).max(1.0);

    for (i, ch) in chars.into_iter().enumerate() {
        let angle = start_angle + (i as f32) * step;
        draw_rotated_glyph(
            &mut rgba,
            size,
            cx,
            cy,
            radius,
            angle,
            ch,
            glyph_scale,
            [240, 246, 255, 240],
            [128, 191, 255, 140],
        );
    }

    rgba
}

/// 1:1 port of `createContactShadowTexture()` (`src/cdModel.js` lines 371-393)
pub fn create_contact_shadow_texture(size: usize) -> Vec<u8> {
    let mut rgba = vec![0u8; size * size * 4];
    let stops: [(f32, f32); 7] = [
        (0.00, 0.75),
        (0.25, 0.62),
        (0.45, 0.42),
        (0.65, 0.22),
        (0.80, 0.08),
        (0.92, 0.02),
        (1.00, 0.00),
    ];
    let half = size as f32 * 0.5;

    for y in 0..size {
        for x in 0..size {
            let dx = (x as f32 - half) / half;
            let dy = (y as f32 - half) / half;
            let r = (dx * dx + dy * dy).sqrt().clamp(0.0, 1.0);

            let mut alpha = 0.0f32;
            for w in stops.windows(2) {
                let (r0, a0) = w[0];
                let (r1, a1) = w[1];
                if r >= r0 && r <= r1 {
                    let t = (r - r0) / (r1 - r0).max(1e-5);
                    alpha = a0 + (a1 - a0) * t;
                    break;
                }
            }

            let idx = (y * size + x) * 4;
            rgba[idx] = 4;
            rgba[idx + 1] = 6;
            rgba[idx + 2] = 12;
            rgba[idx + 3] = (alpha * 255.0).clamp(0.0, 255.0) as u8;
        }
    }
    rgba
}

fn ascii_fallback(input: &str, fallback: &str) -> String {
    let filtered: String = input
        .chars()
        .map(|c| if c.is_ascii_graphic() || c == ' ' { c } else { '*' })
        .collect();
    let trimmed = filtered.trim_matches(|c: char| c == '*' || c == ' ');
    if trimmed.len() >= 2 {
        filtered.chars().take(28).collect()
    } else {
        fallback.to_string()
    }
}

fn fill_rect_alpha(buf: &mut [u8], stride: usize, x0: usize, y0: usize, w: usize, h: usize, c: [u8; 4]) {
    let a = c[3] as f32 / 255.0;
    for y in y0..(y0 + h).min(stride) {
        for x in x0..(x0 + w).min(stride) {
            let idx = (y * stride + x) * 4;
            buf[idx] = (buf[idx] as f32 * (1.0 - a) + c[0] as f32 * a) as u8;
            buf[idx + 1] = (buf[idx + 1] as f32 * (1.0 - a) + c[1] as f32 * a) as u8;
            buf[idx + 2] = (buf[idx + 2] as f32 * (1.0 - a) + c[2] as f32 * a) as u8;
            buf[idx + 3] = 255;
        }
    }
}

fn stroke_rect_alpha(
    buf: &mut [u8],
    stride: usize,
    x0: usize,
    y0: usize,
    w: usize,
    h: usize,
    thick: usize,
    c: [u8; 4],
) {
    fill_rect_alpha(buf, stride, x0, y0, w, thick, c);
    fill_rect_alpha(buf, stride, x0, y0 + h.saturating_sub(thick), w, thick, c);
    fill_rect_alpha(buf, stride, x0, y0, thick, h, c);
    fill_rect_alpha(buf, stride, x0 + w.saturating_sub(thick), y0, thick, h, c);
}

fn stroke_circle_alpha(
    buf: &mut [u8],
    stride: usize,
    cx: f32,
    cy: f32,
    radius: f32,
    half_width: f32,
    c: [u8; 4],
) {
    let min_x = (cx - radius - half_width - 1.0).max(0.0) as usize;
    let max_x = (cx + radius + half_width + 1.0).min(stride as f32 - 1.0) as usize;
    let min_y = (cy - radius - half_width - 1.0).max(0.0) as usize;
    let max_y = (cy + radius + half_width + 1.0).min(stride as f32 - 1.0) as usize;
    let base_a = c[3] as f32 / 255.0;

    for y in min_y..=max_y {
        for x in min_x..=max_x {
            let d = (((x as f32 - cx).powi(2) + (y as f32 - cy).powi(2)).sqrt() - radius).abs();
            if d <= half_width {
                let aa = (1.0 - d / half_width) * base_a;
                let idx = (y * stride + x) * 4;
                buf[idx] = (buf[idx] as f32 * (1.0 - aa) + c[0] as f32 * aa) as u8;
                buf[idx + 1] = (buf[idx + 1] as f32 * (1.0 - aa) + c[1] as f32 * aa) as u8;
                buf[idx + 2] = (buf[idx + 2] as f32 * (1.0 - aa) + c[2] as f32 * aa) as u8;
            }
        }
    }
}

fn draw_bitmap_text_centered(
    buf: &mut [u8],
    stride: usize,
    center_x: usize,
    y: usize,
    text: &str,
    scale: usize,
    color: [u8; 4],
) {
    let char_advance = 6 * scale;
    let total_w = text.chars().count() * char_advance;
    let start_x = center_x.saturating_sub(total_w / 2);
    draw_bitmap_text(buf, stride, start_x, y, text, scale, color);
}

fn draw_bitmap_text(
    buf: &mut [u8],
    stride: usize,
    x: usize,
    y: usize,
    text: &str,
    scale: usize,
    color: [u8; 4],
) {
    let mut cur_x = x;
    let advance = 6 * scale;
    for ch in text.chars() {
        if cur_x + 5 * scale >= stride {
            break;
        }
        let rows = glyph_5x7(ch);
        for (ry, row_bits) in rows.iter().enumerate() {
            for rx in 0..5usize {
                if (row_bits >> (4 - rx)) & 1 == 1 {
                    fill_rect_alpha(buf, stride, cur_x + rx * scale, y + ry * scale, scale, scale, color);
                }
            }
        }
        cur_x += advance;
    }
}

fn draw_rotated_glyph(
    buf: &mut [u8],
    stride: usize,
    cx: f32,
    cy: f32,
    radius: f32,
    angle: f32,
    ch: char,
    scale: f32,
    fg: [u8; 4],
    glow: [u8; 4],
) {
    let rows = glyph_5x7(ch);
    let cos_a = angle.cos();
    let sin_a = angle.sin();

    for (ry, row_bits) in rows.iter().enumerate() {
        for rx in 0..5usize {
            if (row_bits >> (4 - rx)) & 1 == 0 {
                continue;
            }
            let lx = (rx as f32 - 2.0) * scale * 1.45;
            let ly = -radius + (ry as f32 - 3.0) * scale * 1.45;
            let wx = cx + lx * cos_a - ly * sin_a;
            let wy = cy + lx * sin_a + ly * cos_a;

            let px = wx.round() as isize;
            let py = wy.round() as isize;
            // Subtle ice-blue laser glow halo + crisp core pixel
            for oy in -1..=1isize {
                for ox in -1..=1isize {
                    let tx = px + ox;
                    let ty = py + oy;
                    if tx >= 0 && ty >= 0 && (tx as usize) < stride && (ty as usize) < stride {
                        let idx = ((ty as usize) * stride + (tx as usize)) * 4;
                        let col = if ox == 0 && oy == 0 { fg } else { glow };
                        if col[3] >= buf[idx + 3] {
                            buf[idx] = col[0];
                            buf[idx + 1] = col[1];
                            buf[idx + 2] = col[2];
                            buf[idx + 3] = col[3];
                        }
                    }
                }
            }
        }
    }
}

/// Compact 5x7 uppercase & symbol bitmap font for zero-dependency native texture typography
fn glyph_5x7(c: char) -> [u8; 7] {
    match c.to_ascii_uppercase() {
        'A' => [0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
        'B' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110],
        'C' => [0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110],
        'D' => [0b11100, 0b10010, 0b10001, 0b10001, 0b10001, 0b10010, 0b11100],
        'E' => [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111],
        'F' => [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000],
        'G' => [0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01110],
        'H' => [0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
        'I' => [0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
        'J' => [0b00111, 0b00010, 0b00010, 0b00010, 0b10010, 0b10010, 0b01100],
        'K' => [0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001],
        'L' => [0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111],
        'M' => [0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001],
        'N' => [0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001],
        'O' => [0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
        'P' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000],
        'Q' => [0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101],
        'R' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001],
        'S' => [0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110],
        'T' => [0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100],
        'U' => [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
        'V' => [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
        'W' => [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001],
        'X' => [0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001],
        'Y' => [0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100],
        'Z' => [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111],
        '0' => [0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110],
        '1' => [0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
        '2' => [0b01110, 0b10001, 0b00001, 0b00110, 0b01000, 0b10000, 0b11111],
        '3' => [0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110],
        '4' => [0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010],
        '5' => [0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110],
        '6' => [0b01110, 0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110],
        '7' => [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000],
        '8' => [0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110],
        '9' => [0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00001, 0b01110],
        '-' => [0b00000, 0b00000, 0b00000, 0b11111, 0b00000, 0b00000, 0b00000],
        '.' => [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b01100, 0b01100],
        ':' => [0b00000, 0b01100, 0b01100, 0b00000, 0b01100, 0b01100, 0b00000],
        '/' => [0b00001, 0b00010, 0b00010, 0b00100, 0b01000, 0b01000, 0b10000],
        '*' | '·' => [0b00000, 0b00100, 0b01110, 0b00100, 0b00000, 0b00000, 0b00000],
        '[' | '(' => [0b01110, 0b01000, 0b01000, 0b01000, 0b01000, 0b01000, 0b01110],
        ']' | ')' => [0b01110, 0b00010, 0b00010, 0b00010, 0b00010, 0b00010, 0b01110],
        '"' => [0b01010, 0b01010, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000],
        '&' => [0b01100, 0b10010, 0b01100, 0b01010, 0b10001, 0b10010, 0b01101],
        _ => [0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000],
    }
}
