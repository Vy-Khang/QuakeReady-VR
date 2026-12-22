// Shared pieces of the spell shaders (rune circles, toon fire, noise).
// The techniques follow the open-source web game "Small Magic" by @blendi (MIT licence, https://patch.gg/play/blendi/small-magic):
// its rune circle, its fire painted in a few flat tones, its billows, its accretion disc and its funnel were rewritten here for Unity URP.
#ifndef QR_MAGIC_INCLUDED
#define QR_MAGIC_INCLUDED

float qrMod(float x, float y) { return x - y * floor(x / y); }

float qrHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

float qrNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(qrHash(i), qrHash(i + float2(1, 0)), f.x), lerp(qrHash(i + float2(0, 1)), qrHash(i + float2(1, 1)), f.x), f.y);
}

float qrHash3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

float qrNoise3(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(qrHash3(i), qrHash3(i + float3(1, 0, 0)), f.x), lerp(qrHash3(i + float3(0, 1, 0)), qrHash3(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(qrHash3(i + float3(0, 0, 1)), qrHash3(i + float3(1, 0, 1)), f.x), lerp(qrHash3(i + float3(0, 1, 1)), qrHash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

// the colour of fire by how hot it is: deep red where it dies, orange, yellow, nearly white at its heart
float3 qrFireCol(float hot)
{
    float3 c = lerp(float3(0.6, 0.03, 0.0), float3(1.0, 0.24, 0.02), smoothstep(0.0, 0.32, hot));
    c = lerp(c, float3(1.0, 0.6, 0.1), smoothstep(0.28, 0.62, hot));
    c = lerp(c, float3(1.0, 0.92, 0.6), smoothstep(0.62, 0.98, hot));
    return c * (1.0 + 1.6 * hot * hot);          // brighter than white in the middle: the bloom makes it glow
}

// ---------------------------------------------------------------- the rune circle
// one sign out of the atlas (8 by 4 signs)
float qrGlyph(TEXTURE2D_PARAM(runes, smp), float id, float2 uv)
{
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return 0.0;
    float g = qrMod(floor(id), 32.0);
    float2 cell = float2(qrMod(g, 8.0), 3.0 - floor(g / 8.0));
    return SAMPLE_TEXTURE2D_LOD(runes, smp, (cell + uv) / float2(8.0, 4.0), 0).r;
}

// a stroke of half-width w, at distance d: never thinner than one pixel, fainter instead
float qrLine(float d, float w, float px)
{
    float ww = max(w, px * 0.75);
    return (1.0 - smoothstep(ww - px * 0.75, ww + px * 0.75, d)) * min(1.0, w / ww);
}

// c: -1..1 across the circle. sides: the corners of the figure in it. turn: how far its parts have turned.
// written: 0..1, the circle is drawn from the rim inward by a bright point. px: the size of one pixel in the same measure.
float qrSigil(TEXTURE2D_PARAM(runes, smp), float2 c, float sides, float turn, float written, float px)
{
    float r = length(c);
    if (r > 1.0 || written <= 0.0) return 0.0;
    float a = atan2(c.y, c.x), seg = 6.2832 / sides, I = 0.0;
    // the rim, and the marks of a dial in it (every eighth one is longer)
    I += qrLine(abs(r - 0.972), 0.02, px) + qrLine(abs(r - 0.9), 0.006, px);
    float ta = (a + turn * 0.3) / 6.2832 * 96.0;
    I += qrLine(abs(frac(ta) - 0.5) / 96.0 * 6.2832 * r, 0.004, px) * step(0.908, r) * step(r, 0.927 + 0.022 * step(qrMod(floor(ta), 8.0), 0.5));
    // a band of runes
    float k1 = (a + turn) / 6.2832 * 22.0;
    I += qrGlyph(TEXTURE2D_ARGS(runes, smp), floor(k1) * 5.0 + 3.0, float2(frac(k1) * 1.16 - 0.08, (r - 0.757) / 0.13));
    I += qrLine(abs(r - 0.742), 0.006, px);
    // a broken ring
    I += qrLine(abs(r - 0.705), 0.005, px) * step(0.36, frac((a - turn * 0.6) / 6.2832 * 30.0));
    // the figure, turning the other way
    float a2 = a - turn * 0.7, f = floor(a2 / seg + 0.5), al = a2 - f * seg, am = a2 + seg * 0.5;
    am -= floor(am / seg + 0.5) * seg;
    float dR = length(r * float2(cos(al), sin(al)) - float2(0.66, 0.0)), clearing = smoothstep(0.088, 0.1, dR) * step(r, 0.672);
    I += qrLine(abs(r * cos(am) - 0.66 * cos(seg * 0.5)), 0.006, px) * clearing;
    // the star through it, and a rosette of arcs
    float star = 9.0, rose = 9.0;
    for (int j = -1; j <= 1; j++)
    {
        float aj = al + float(j) * seg;
        float2 p = r * float2(cos(aj), sin(aj));
        if (sides > 3.5) star = min(star, abs(p.x - 0.66 * cos(seg)) + step(seg, abs(aj)) * 9.0);
        rose = min(rose, abs(length(p - float2(0.33, 0.0)) - 0.33));
    }
    if (sides < 3.5) star = abs(r * cos(al) - 0.66 * cos(seg * 0.5));
    I += qrLine(star, 0.005, px) * clearing * 0.9 + qrLine(rose, 0.004, px) * clearing * step(0.37, r) * 0.55;
    // a small circle at each corner, with its rune
    float2 q = r * float2(cos(al), sin(al)) - float2(0.66, 0.0);
    I += qrLine(abs(dR - 0.088), 0.006, px) + qrGlyph(TEXTURE2D_ARGS(runes, smp), f * 7.0 + 11.0, float2(q.y, q.x) / 0.125 + 0.5) * step(dR, 0.08);
    // inside: two rings, a smaller band of runes going the other way, a small figure, and the bright heart
    I += qrLine(abs(r - 0.36), 0.007, px) + qrLine(abs(r - 0.335), 0.004, px) + qrLine(abs(r - 0.225), 0.005, px);
    float k2 = (a - turn * 1.3) / 6.2832 * 12.0;
    I += qrGlyph(TEXTURE2D_ARGS(runes, smp), floor(k2) * 3.0 + 17.0, float2(frac(k2) * 1.2 - 0.1, (r - 0.238) / 0.088));
    float a3 = a + turn * 1.1 + seg * 0.5;
    a3 -= floor(a3 / seg + 0.5) * seg;
    I += qrLine(abs(r * cos(a3) - 0.2 * cos(seg * 0.5)), 0.005, px) * step(r, 0.205);
    I += (1.0 - smoothstep(0.035, 0.05, r)) * 1.5 + qrLine(abs(r - 0.085), 0.004, px);
    // written: the rim first, then the runes and the figure, then the inside; each part is drawn round by a bright point
    float zone = r > 0.89 ? 0.0 : (r > 0.69 ? 1.0 : (r > 0.345 ? 2.0 : 3.0));
    float pz = clamp(written * 4.6 - zone, 0.0, 1.0), af = frac(a / 6.2832 + 0.27 * zone + 0.5);
    return I * (step(af, pz) + (1.0 - step(1.0, pz)) * step(0.001, pz) * exp(-(af - pz) * (af - pz) * 1600.0) * 2.5);
}

#endif
