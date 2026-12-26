use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct ExtractedPalette {
    pub primary: [f32; 3],
    pub secondary: [f32; 3],
    pub accent: [f32; 3],
    /// Distinctly shifted saturation/lightness plinth color for Vinyl/Phonograph base
    pub vinyl_plinth: [f32; 3],
    /// Luminous cover-extracted colored-transparent crystal tint for Cassette shell
    #[serde(default = "default_cassette_crystal")]
    pub cassette_crystal: [f32; 3],
    /// Coordinated metallic anodizing tint for Cassette open-reel flanges & micro-accents
    #[serde(default = "default_cassette_accent")]
    pub cassette_accent: [f32; 3],
    /// Cover-adaptive primary matte/anodized Cassette shell body color
    #[serde(default = "default_cassette_shell")]
    pub cassette_shell: [f32; 3],
    /// Contrast-protected precision bezel & structural trim color for Cassette
    #[serde(default = "default_cassette_trim")]
    pub cassette_trim: [f32; 3],
    pub primary_hex: String,
    pub secondary_hex: String,
    pub accent_hex: String,
    pub vinyl_plinth_hex: String,
}

fn default_cassette_crystal() -> [f32; 3] {
    [0.24, 0.56, 0.92]
}

fn default_cassette_accent() -> [f32; 3] {
    [0.36, 0.62, 0.92]
}

fn default_cassette_shell() -> [f32; 3] {
    [0.22, 0.25, 0.30]
}

fn default_cassette_trim() -> [f32; 3] {
    [0.78, 0.81, 0.86]
}

impl Default for ExtractedPalette {
    fn default() -> Self {
        Self {
            primary: [0.27, 0.36, 0.58],
            secondary: [0.13, 0.18, 0.31],
            accent: [0.47, 0.35, 0.66],
            vinyl_plinth: [0.22, 0.25, 0.34],
            cassette_crystal: default_cassette_crystal(),
            cassette_accent: default_cassette_accent(),
            cassette_shell: default_cassette_shell(),
            cassette_trim: default_cassette_trim(),
            primary_hex: "#455c94".to_string(),
            secondary_hex: "#212e4f".to_string(),
            accent_hex: "#7859a8".to_string(),
            vinyl_plinth_hex: "#384057".to_string(),
        }
    }
}

fn to_hex(rgb: [f32; 3]) -> String {
    let r = (rgb[0].clamp(0.0, 1.0) * 255.0).round() as u8;
    let g = (rgb[1].clamp(0.0, 1.0) * 255.0).round() as u8;
    let b = (rgb[2].clamp(0.0, 1.0) * 255.0).round() as u8;
    format!("#{r:02x}{g:02x}{b:02x}")
}

fn rgb_to_hsl(rgb: [f32; 3]) -> [f32; 3] {
    let (r, g, b) = (rgb[0], rgb[1], rgb[2]);
    let max = r.max(g).max(b);
    let min = r.min(g).min(b);
    let l = (max + min) * 0.5;
    if (max - min).abs() < 1e-5 {
        return [0.0, 0.0, l];
    }
    let d = max - min;
    let s = if l > 0.5 { d / (2.0 - max - min) } else { d / (max + min) };
    let mut h = if (max - r).abs() < 1e-5 {
        (g - b) / d + if g < b { 6.0 } else { 0.0 }
    } else if (max - g).abs() < 1e-5 {
        (b - r) / d + 2.0
    } else {
        (r - g) / d + 4.0
    };
    h /= 6.0;
    [h, s, l]
}

fn hsl_to_rgb(hsl: [f32; 3]) -> [f32; 3] {
    let (h, s, l) = (hsl[0], hsl[1], hsl[2]);
    if s <= 1e-5 {
        return [l, l, l];
    }
    let hue2rgb = |p: f32, q: f32, mut t: f32| -> f32 {
        if t < 0.0 { t += 1.0; }
        if t > 1.0 { t -= 1.0; }
        if t < 1.0 / 6.0 { return p + (q - p) * 6.0 * t; }
        if t < 0.5 { return q; }
        if t < 2.0 / 3.0 { return p + (q - p) * (2.0 / 3.0 - t) * 6.0; }
        p
    };
    let q = if l < 0.5 { l * (1.0 + s) } else { l + s - l * s };
    let p = 2.0 * l - q;
    [
        hue2rgb(p, q, h + 1.0 / 3.0),
        hue2rgb(p, q, h),
        hue2rgb(p, q, h - 1.0 / 3.0),
    ]
}

/// Extract dominant, secondary, accent, and distinct vinyl-plinth colors from RGBA8 artwork.
pub fn extract_palette_from_rgba(rgba: &[u8], width: u32, height: u32) -> ExtractedPalette {
    if width == 0 || height == 0 || rgba.len() < (width * height * 4) as usize {
        return ExtractedPalette::default();
    }

    let step_x = (width / 24).max(1);
    let step_y = (height / 24).max(1);
    let mut samples: Vec<[f32; 3]> = Vec::with_capacity(600);
    let mut all_opaque: Vec<[f32; 3]> = Vec::with_capacity(625);

    let mut y = 0;
    while y < height {
        let mut x = 0;
        while x < width {
            let idx = ((y * width + x) * 4) as usize;
            let a = rgba[idx + 3];
            if a > 64 {
                let rgb = [
                    rgba[idx] as f32 / 255.0,
                    rgba[idx + 1] as f32 / 255.0,
                    rgba[idx + 2] as f32 / 255.0,
                ];
                all_opaque.push(rgb);
                let lum = 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2];
                if lum > 0.05 && lum < 0.94 {
                    samples.push(rgb);
                }
            }
            x += step_x;
        }
        y += step_y;
    }

    if all_opaque.is_empty() {
        return ExtractedPalette::default();
    }
    // Fallback for pure black/white covers where midtone `samples` had < 4 pixels
    if samples.len() < 4 {
        samples = all_opaque.clone();
    }
    if samples.len() < 4 {
        return ExtractedPalette::default();
    }

    // 4-cluster K-Means (6 iterations)
    let mut centroids = [
        samples[0],
        samples[samples.len() / 3],
        samples[(samples.len() * 2) / 3],
        samples[samples.len() - 1],
    ];
    let mut counts = [0usize; 4];

    for _ in 0..6 {
        let mut sums = [[0.0f32; 3]; 4];
        counts = [0usize; 4];
        for s in &samples {
            let mut best_k = 0;
            let mut best_d = f32::MAX;
            for (k, c) in centroids.iter().enumerate() {
                let d = (s[0] - c[0]).powi(2) + (s[1] - c[1]).powi(2) + (s[2] - c[2]).powi(2);
                if d < best_d {
                    best_d = d;
                    best_k = k;
                }
            }
            sums[best_k][0] += s[0];
            sums[best_k][1] += s[1];
            sums[best_k][2] += s[2];
            counts[best_k] += 1;
        }
        for k in 0..4 {
            if counts[k] > 0 {
                centroids[k] = [
                    sums[k][0] / counts[k] as f32,
                    sums[k][1] / counts[k] as f32,
                    sums[k][2] / counts[k] as f32,
                ];
            }
        }
    }

    let mut ranked: Vec<(usize, f32, [f32; 3])> = (0..4)
        .map(|k| {
            let hsl = rgb_to_hsl(centroids[k]);
            let score = counts[k] as f32 * (0.6 + hsl[1] * 0.9);
            (k, score, centroids[k])
        })
        .collect();
    ranked.sort_by(|a, b| b.1.partial_cmp(&a.1).unwrap_or(std::cmp::Ordering::Equal));

    let primary = ranked[0].2;
    let secondary = ranked[1].2;
    let accent = ranked[2].2;

    // Vinyl plinth intentionally shifts saturation/lightness so it never blends flatly into background
    let p_hsl = rgb_to_hsl(primary);
    let plinth_hsl = [
        (p_hsl[0] + 0.04) % 1.0,
        (p_hsl[1] * 0.55).clamp(0.12, 0.42),
        if p_hsl[2] > 0.45 { 0.24 } else { 0.36 },
    ];
    let vinyl_plinth = hsl_to_rgb(plinth_hsl);

    // =========================================================================
    // Cover-Adaptive 3-Archetype Smart Palette Engine for Compact Cassette:
    // Evaluates ALL opaque pixels (including pure black & pure white backgrounds!)
    // so tiny chromatic noise or localized dots never hijack monochrome/dark covers.
    // =========================================================================
    let total_px = all_opaque.len().max(1) as f32;
    let mut dark_count = 0usize;
    let mut lum_sum = 0.0f32;
    let mut avg_rgb = [0.0f32; 3];
    let mut chromatic_count = 0usize;

    let mut hue_weights = [0.0f32; 12];
    let mut hue_sin = [0.0f32; 12];
    let mut hue_cos = [0.0f32; 12];
    let mut hue_sat_sum = [0.0f32; 12];
    let mut hue_lum_sum = [0.0f32; 12];
    let mut hue_px_count = [0usize; 12];

    for px in &all_opaque {
        let lum = 0.2126 * px[0] + 0.7152 * px[1] + 0.0722 * px[2];
        lum_sum += lum;
        avg_rgb[0] += px[0];
        avg_rgb[1] += px[1];
        avg_rgb[2] += px[2];
        if lum < 0.18 {
            dark_count += 1;
        }
        let hsl = rgb_to_hsl(*px);
        // True perceptual chroma gate: ignore slight compression/film-grain warmth on gray covers
        let chroma = (px[0].max(px[1]).max(px[2])) - (px[0].min(px[1]).min(px[2]));
        if hsl[1] > 0.18 && chroma > 0.11 && lum > 0.05 && lum < 0.94 {
            chromatic_count += 1;
            let bucket = ((hsl[0] * 12.0).floor() as usize).min(11);
            let ang = hsl[0] * std::f32::consts::TAU;
            // Weight primarily by area + moderate saturation so dominant themes win over tiny neon specks
            let w = 0.55 + hsl[1] * 0.75;
            hue_weights[bucket] += w;
            hue_sin[bucket] += ang.sin() * w;
            hue_cos[bucket] += ang.cos() * w;
            hue_sat_sum[bucket] += hsl[1] * w;
            hue_lum_sum[bucket] += hsl[2] * w;
            hue_px_count[bucket] += 1;
        }
    }

    let mean_lum = lum_sum / total_px;
    avg_rgb[0] /= total_px;
    avg_rgb[1] /= total_px;
    avg_rgb[2] /= total_px;
    let avg_hsl = rgb_to_hsl(avg_rgb);
    let dark_ratio = dark_count as f32 / total_px;
    let chromatic_ratio = chromatic_count as f32 / total_px;

    let mut best_b = 0usize;
    for b in 1..12 {
        if hue_weights[b] > hue_weights[best_b] {
            best_b = b;
        }
    }
    let has_accent_hue = hue_px_count[best_b] >= 3 && hue_weights[best_b] > 0.5;
    let (dom_h, dom_s, dom_l) = if has_accent_hue {
        let mut mean_ang = hue_sin[best_b].atan2(hue_cos[best_b]);
        if mean_ang < 0.0 {
            mean_ang += std::f32::consts::TAU;
        }
        let h = (mean_ang / std::f32::consts::TAU).clamp(0.0, 1.0);
        let w = hue_weights[best_b].max(1e-4);
        (h, (hue_sat_sum[best_b] / w).clamp(0.18, 0.92), (hue_lum_sum[best_b] / w).clamp(0.15, 0.82))
    } else {
        (avg_hsl[0], avg_hsl[1].min(0.08), mean_lum.clamp(0.20, 0.75))
    };

    let (cassette_shell, cassette_trim, cassette_accent, cassette_crystal) = if chromatic_ratio < 0.13 {
        // Archetype A: Monochrome / Low-Saturation Grayscale Cover (e.g. Linkin Park - LIVING THINGS)
        // Shell follows the cover's true brightness & subtle cool/warm neutral cast without false color!
        let subtle_s = avg_hsl[1].min(0.055);
        let shell_l = if mean_lum >= 0.48 {
            // Light gray / white cover -> refined ceramic fog-silver / light titanium gray
            (0.62 + (mean_lum - 0.48) * 0.28).clamp(0.60, 0.76)
        } else if mean_lum >= 0.24 {
            // Mid-tone gray cover -> machined slate / gunmetal gray
            (0.28 + (mean_lum - 0.24) * 0.55).clamp(0.28, 0.44)
        } else {
            // Dark monochrome cover -> matte obsidian charcoal
            (0.14 + mean_lum * 0.25).clamp(0.13, 0.20)
        };
        let shell = hsl_to_rgb([avg_hsl[0], subtle_s, shell_l]);
        let trim = if shell_l > 0.48 {
            // Dark anodized gunmetal bezels & scale ticks for crisp contrast on light shells
            hsl_to_rgb([avg_hsl[0], subtle_s * 0.8, 0.22])
        } else {
            // Brushed satin titanium-silver bezels on dark/mid shells
            [0.78, 0.80, 0.84]
        };
        let micro_acc = if has_accent_hue {
            hsl_to_rgb([dom_h, (dom_s * 0.75).clamp(0.32, 0.68), dom_l.clamp(0.42, 0.62)])
        } else if shell_l > 0.48 {
            [0.26, 0.28, 0.32]
        } else {
            [0.84, 0.86, 0.90]
        };
        (shell, trim, micro_acc, shell)
    } else if dark_ratio >= 0.52 && chromatic_ratio < 0.46 {
        // Archetype B: Dark / Black Dominant Cover with Localized Color Accents (e.g. Blurryface)
        // Shell stays stealth matte obsidian charcoal; local cover color becomes a crisp collector's micro-accent!
        let shell = hsl_to_rgb([dom_h, 0.07, 0.145]);
        let trim = [0.76, 0.78, 0.82];
        let micro_acc = hsl_to_rgb([dom_h, (dom_s * 0.88).clamp(0.48, 0.78), dom_l.clamp(0.42, 0.58)]);
        let crystal = hsl_to_rgb([dom_h, 0.42, 0.36]);
        (shell, trim, micro_acc, crystal)
    } else {
        // Archetype C: Chromatic Color-Themed Cover
        // Natural industrial matte/anodized saturation (never neon-overdriven!) harmonized with cover lightness
        let p_hsl_dom = rgb_to_hsl(primary);
        let base_h = if p_hsl_dom[1] > 0.16 { p_hsl_dom[0] } else { dom_h };
        let base_s = if p_hsl_dom[1] > 0.16 {
            (p_hsl_dom[1] * 0.68 + dom_s * 0.20).clamp(0.18, 0.48)
        } else {
            (dom_s * 0.62).clamp(0.18, 0.45)
        };
        let base_l = (mean_lum * 0.48 + p_hsl_dom[2] * 0.36 + 0.08).clamp(0.20, 0.66);
        let shell = hsl_to_rgb([base_h, base_s, base_l]);
        let trim = if base_l > 0.48 {
            hsl_to_rgb([base_h, (base_s * 0.45).min(0.20), 0.21])
        } else {
            hsl_to_rgb([base_h, (base_s * 0.25).min(0.14), 0.80])
        };
        let micro_acc = hsl_to_rgb([dom_h, (dom_s * 0.85).clamp(0.42, 0.74), dom_l.clamp(0.45, 0.64)]);
        let crystal = hsl_to_rgb([base_h, (base_s * 1.15).clamp(0.28, 0.62), base_l.clamp(0.32, 0.58)]);
        (shell, trim, micro_acc, crystal)
    };

    ExtractedPalette {
        primary,
        secondary,
        accent,
        vinyl_plinth,
        cassette_crystal,
        cassette_accent,
        cassette_shell,
        cassette_trim,
        primary_hex: to_hex(primary),
        secondary_hex: to_hex(secondary),
        accent_hex: to_hex(accent),
        vinyl_plinth_hex: to_hex(vinyl_plinth),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn monochrome_light_gray_cover_avoids_false_brick_red_shell() {
        // Simulates Linkin Park - LIVING THINGS: mostly cool light-gray (~195,197,199) with dark charcoal figure
        // plus a few tiny warm-gray compression noise pixels (145, 132, 126) that previously hijacked the shell!
        let w = 48u32;
        let h = 48u32;
        let mut rgba = vec![0u8; (w * h * 4) as usize];
        for y in 0..h {
            for x in 0..w {
                let idx = ((y * w + x) * 4) as usize;
                if (16..32).contains(&x) && (14..44).contains(&y) {
                    // Dark charcoal figure
                    rgba[idx] = 28;
                    rgba[idx + 1] = 27;
                    rgba[idx + 2] = 27;
                } else if (x + y) % 19 == 0 {
                    // Slight warm film-grain noise
                    rgba[idx] = 148;
                    rgba[idx + 1] = 136;
                    rgba[idx + 2] = 132;
                } else {
                    // Cool light gray backdrop
                    rgba[idx] = 196;
                    rgba[idx + 1] = 198;
                    rgba[idx + 2] = 200;
                }
                rgba[idx + 3] = 255;
            }
        }
        let pal = extract_palette_from_rgba(&rgba, w, h);
        let shell_hsl = rgb_to_hsl(pal.cassette_shell);
        // Must stay near-neutral (low saturation < 0.08) and light fog-silver (L > 0.55)
        assert!(shell_hsl[1] < 0.08, "Expected neutral monochrome shell, got hsl={shell_hsl:?}");
        assert!(shell_hsl[2] > 0.55, "Expected light fog-silver shell, got hsl={shell_hsl:?}");
    }

    #[test]
    fn dark_cover_with_red_dots_keeps_obsidian_shell_and_crimson_accent() {
        // Simulates Twenty One Pilots - Blurryface: ~82% pure black, ~10% white pattern, ~8% crimson red circles
        let w = 48u32;
        let h = 48u32;
        let mut rgba = vec![0u8; (w * h * 4) as usize];
        for y in 0..h {
            for x in 0..w {
                let idx = ((y * w + x) * 4) as usize;
                if (8..15).contains(&x) && (8..15).contains(&y)
                    || (20..27).contains(&x) && (30..37).contains(&y)
                {
                    // Crimson red accent circles
                    rgba[idx] = 195;
                    rgba[idx + 1] = 28;
                    rgba[idx + 2] = 24;
                } else if (30..36).contains(&x) && (10..18).contains(&y) {
                    // White geometric circles
                    rgba[idx] = 232;
                    rgba[idx + 1] = 232;
                    rgba[idx + 2] = 232;
                } else {
                    // Pure black backdrop
                    rgba[idx] = 4;
                    rgba[idx + 1] = 4;
                    rgba[idx + 2] = 5;
                }
                rgba[idx + 3] = 255;
            }
        }
        let pal = extract_palette_from_rgba(&rgba, w, h);
        let shell_hsl = rgb_to_hsl(pal.cassette_shell);
        let acc_hsl = rgb_to_hsl(pal.cassette_accent);
        assert!(shell_hsl[2] < 0.20, "Expected dark obsidian shell, got hsl={shell_hsl:?}");
        assert!(shell_hsl[1] < 0.12, "Expected low-sat obsidian shell, got hsl={shell_hsl:?}");
        assert!(acc_hsl[1] > 0.45, "Expected vivid crimson micro-accent, got hsl={acc_hsl:?}");
    }
}
