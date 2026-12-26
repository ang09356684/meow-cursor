// The whole cat is a set of capsules and spheres that melt into each other (a signed distance field). Every pixel sends out
// one ray. Coats live on the body parts, not on the screen, so they follow any pose. Port of Shader.swift: same names, same
// order. The numbers come from Rig.cs; both have to change together.

cbuffer Uniforms : register(b0) { float4 u[56]; };
Texture2DArray<float4> Coats : register(t0);
SamplerState Smooth : register(s0);

#define U_VIEW 0
#define U_CAM 1
#define U_EX 2
#define U_EY 3
#define U_EZ 4
#define U_T 5
#define U_SPINE 6
#define U_HEAD 9
#define U_HF 10
#define U_HL 11
#define U_HU 12
#define U_FACE 13
#define U_LEG 14
#define U_TAIL 26
#define U_EYE 42
#define U_NOSE 43
#define U_EARIN 44
#define U_INK 45
#define U_EAR 46
#define U_BODY 52
#define U_BODY2 53
#define U_EYER 54
#define TAILN 8

static const float DEGREES = 180.0 / 3.14159265358979;
static const float EARCUP = 0.040;

// One triangle that covers the whole picture. Clockwise, because Direct3D leaves out the other side.
float4 VMain(uint id : SV_VertexID) : SV_Position {
    return float4(float((id << 1) & 2) * 2.0 - 1.0, 1.0 - float(id & 2) * 2.0, 0, 1);
}

float smin(float a, float b, float k) {
    float h = max(k - abs(a - b), 0.0) / k;
    return min(a, b) - h * h * k * 0.25;
}
float cap(float3 p, float4 a, float4 b, out float h) {
    float3 pa = p - a.xyz, ba = b.xyz - a.xyz;
    h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h) - lerp(a.w, b.w, h);
}
float dot2(float3 v) { return dot(v, v); }
float tri(float3 p, float3 a, float3 b, float3 c) {
    float3 ba = b - a, pa = p - a, cb = c - b, pb = p - b, ac = a - c, pc = p - c, nor = cross(ba, ac);
    float edges = min(min(dot2(ba * saturate(dot(ba, pa) / dot2(ba)) - pa), dot2(cb * saturate(dot(cb, pb) / dot2(cb)) - pb)),
                      dot2(ac * saturate(dot(ac, pc) / dot2(ac)) - pc));
    float plane = dot(nor, pa) * dot(nor, pa) / dot2(nor);
    float sides = sign(dot(cross(ba, nor), pa)) + sign(dot(cross(cb, nor), pb)) + sign(dot(cross(ac, nor), pc));
    return sqrt(sides < 2.0 ? edges : plane);
}

float3 toHead(float3 p) {
    float3 d = p - u[U_HEAD].xyz;
    return float3(dot(d, u[U_HF].xyz), dot(d, u[U_HL].xyz), dot(d, u[U_HU].xyz)) / u[U_BODY].x;
}
float dSpine(float3 p, out float uu) {
    float h1, h2, h3;
    float a = cap(p, u[U_SPINE], u[U_SPINE + 1], h1);
    float b = cap(p, u[U_SPINE + 1], u[U_SPINE + 2], h2);
    float H = u[U_BODY].x, nk = u[U_BODY2].z;
    float4 nb = float4(u[U_HEAD].xyz - (u[U_HF].xyz + u[U_HU].xyz) * (0.07 * H), 0.086 * nk);
    float4 na = float4(u[U_SPINE + 2].xyz, 0.098 * nk);
    float c = cap(p, na, nb, h3);
    uu = c < min(a, b) ? 1.0 + h3 * 0.4 : a < b ? h1 * 0.5 : 0.5 + h2 * 0.5;
    return smin(smin(a, b, 0.05), c, 0.08);
}
float dLeg(float3 p, int i, out float uu) {
    float h1, h2;
    int o = U_LEG + i * 3;
    float a = cap(p, u[o], u[o + 1], h1), b = cap(p, u[o + 1], u[o + 2], h2);
    float th = u[U_BODY].w;
    float3 toe = u[o + 2].xyz + float3(0.022, 0, -0.002) * th;
    float c = length((p - toe) * float3(0.88, 1, 1)) - 0.050 * th;
    uu = c < min(a, b) ? 1.0 : a < b ? h1 * 0.5 : 0.5 + h2 * 0.45;
    return smin(smin(a, b, 0.03), c, 0.02);
}
float dTail(float3 p, out float uu) {
    float m = 1e9;
    uu = 0;
    [loop] for (int i = 0; i < TAILN - 1; i++) {
        float h, d = cap(p, u[U_TAIL + i], u[U_TAIL + i + 1], h);
        if (d < m) { m = d; uu = (float(i) + h) / float(TAILN - 1); }
    }
    return m;
}
float dSkull(float3 q) {
    // A wedge: wide at the top, narrow at the chin, with a muzzle that sticks out.
    float d = length(q * float3(1.04, 0.95, 1.06) - float3(0, 0, 0.012)) - 0.188;
    float3 m = float3(q.x, abs(q.y), q.z);
    d = smin(d, length(m - float3(0.060, 0.066, -0.055)) - 0.104, 0.07);
    return smin(d, length(m - float3(0.166, 0.022, -0.070)) - 0.058, 0.055);
}
float dEar(float3 p, int i) {
    // Two triangles folded into a V, so that an ear has a width from every direction.
    int o = U_EAR + i * 3;
    float3 A = u[o].xyz, B = u[o + 1].xyz, T = u[o + 2].xyz;
    float3 M = (A + B) * 0.5 - normalize(cross(B - A, T - A)) * ((i == 0 ? EARCUP : -EARCUP) * u[U_BODY2].y);
    return min(tri(p, A, M, T), tri(p, M, B, T)) - 0.028;
}

float mapD(float3 p) {
    float bd = length(p - float3(0.03, 0, 0.38)) - u[U_BODY].z;
    float nearest = bd;
    [branch] if (bd <= 0.25) {
        float t, torso = dSpine(p, t), body = torso;
        [loop] for (int i = 0; i < 4; i++) body = min(body, smin(torso, dLeg(p, i, t), 0.05));
        body = min(body, smin(torso, dTail(p, t), 0.035));
        float hb = length(p - u[U_HEAD].xyz) - u[U_BODY2].x;
        nearest = body;
        [branch] if (hb <= body) {
            float head = dSkull(toHead(p)) * u[U_BODY].x;
            head = smin(head, min(dEar(p, 0), dEar(p, 1)), 0.03);
            nearest = smin(body, head, 0.012);
        }
    }
    return nearest;
}

// ---- The coat: one picture for each body part, drawn by CoatPainter ----
float3 coat(int part, float2 uv, float lod) {
    // The same numbers as Coat.Canvas.
    float4 r = part == 0 ? float4(-0.1, 1.72, -180, 360) : part == 1 ? float4(-180, 360, -90, 180)
             : part >= 7 ? float4(0, 1, -1, 2) : part == 6 ? float4(0, 1, -180, 360) : float4(-0.1, 1.2, -180, 360);
    float2 t = float2((uv.x - r.x) / r.y, (uv.y - r.z) / r.w);
    if (part != 1) t.x = clamp(t.x, 0.01, 0.99);
    if (part == 1 || part >= 7) t.y = clamp(t.y, 0.01, 0.99);
    return Coats.SampleLevel(Smooth, float3(t.x, 1.0 - t.y, part), lod).rgb;
}

float cover(float width, float d) { return 1.0 - smoothstep(-width, width, d); }

float3 eye(float3 c, float2 f, int s, float3 ink, float3 lid, float ae) {
    float open = u[U_T].w, happy = u[U_HF].w, dizzy = u[U_FACE].z;
    float2 e = (f - float2(0.092 * s, 0.012)) / u[U_BODY].y;
    if (happy > 0.5) {
        float d = abs(length(e - float2(0, -0.022)) - 0.044) - 0.0085;
        return lerp(c, lid, cover(ae, d) * step(-0.012, e.y));
    }
    if (open < 0.22) {
        float d = abs(length(e - float2(0, 0.040)) - 0.050) - 0.0085;
        return lerp(c, lid, cover(ae, d) * step(e.y, 0.014));
    }
    float2 er = float2(0.054, 0.062 * open);
    float d = (length(e / er) - 1.0) * min(er.x, er.y);
    c = lerp(c, ink, cover(ae, d - 0.010));
    c = lerp(c, dizzy > 0.5 ? float3(1, 1, 1) : u[s > 0 ? U_EYE : U_EYER].rgb, cover(ae, d));   // the positive side is the left eye of the cat
    float2 l = e - u[U_FACE].xy;
    if (dizzy > 0.5) {
        float a = atan2(l.y, l.x), r = length(l);
        return lerp(c, ink, smoothstep(0.1, 0.5, sin(r * 210.0 - a * s + u[U_VIEW].w * 9.0)) * step(d, 0.0));
    }
    float pd = max((length(l / float2(0.034, 0.043)) - 1.0) * 0.034, d);
    c = lerp(c, float3(0.07, 0.06, 0.07), cover(ae, pd));
    float hd = max(length(e - float2(-0.013, 0.020)) - 0.0125, d);
    return lerp(c, float3(1, 1, 1), cover(ae, hd));
}
float3 face(float3 c, float3 q, float px) {
    float2 f = q.yz;
    float mouth = u[U_HL].w, aa = px * 0.75;
    float3 ink = float3(0.13, 0.10, 0.10);
    // On black fur a closed eye needs a light line.
    float3 lid = dot(c, float3(0.3, 0.6, 0.1)) < 0.4 ? float3(0.80, 0.74, 0.72) : ink;
    c = eye(c, f, -1, ink, lid, aa / u[U_BODY].y);
    c = eye(c, f, 1, ink, lid, aa / u[U_BODY].y);
    float2 n = (f - float2(0, -0.048)) / 1.15;
    float nd = max(abs(n.x) * 0.80 - n.y * 0.60 - 0.0135, n.y - 0.0125);
    float2 mm = f - float2(0, -0.062);
    if (mouth > 0.08) {
        float2 mc = f - float2(0, -0.088 - 0.012 * mouth);
        float md = (length(mc / float2(0.030 + 0.012 * mouth, 0.036 * mouth + 0.004)) - 1.0) * 0.02;
        c = lerp(c, float3(0.42, 0.13, 0.15), cover(aa, md));
        float td = max(length((mc - float2(0, -0.020 * mouth)) / float2(1.2, 1)) - 0.018 * mouth, md);
        c = lerp(c, float3(0.95, 0.55, 0.56), cover(aa, td));
    } else {
        float2 w = float2(abs(mm.x) - 0.021, mm.y + 0.012);
        float wd = max(abs(length(w) - 0.021) - 0.0045, w.y);
        c = lerp(c, ink, 0.85 * cover(aa, wd));
    }
    // The dark rim keeps the nose apart from patches next to it; thicker at the sides it looks like nostrils.
    float rim = lerp(0.0062, 0.0030, smoothstep(0.004, 0.012, n.y));
    c = lerp(c, u[U_NOSE].rgb * float3(0.40, 0.30, 0.32), cover(aa, nd - rim));
    return lerp(c, u[U_NOSE].rgb, cover(aa, nd));
}

float3 earColour(float3 p, int s, float lod) {
    int o = U_EAR + s * 3;
    float3 A = u[o].xyz, B = u[o + 1].xyz, T = u[o + 2].xyz, mid = (A + B) * 0.5;
    float3 ab = normalize(B - A), nr = normalize(cross(B - A, T - A)) * (s == 0 ? 1.0 : -1.0);
    float3 ht = normalize(cross(nr, ab));
    if (dot(ht, T - mid) < 0.0) ht = -ht;
    float eu = saturate(dot(p - mid, ht) / dot(T - mid, ht));
    float ctr = dot(T - mid, ab) * eu;
    float w = (dot(p - mid, ab) - ctr) / (length(B - A) * 0.5 * (1.0 - eu) + 0.016);
    float3 ec = coat(7 + s, float2(eu, clamp(w, -1.0, 1.0)), lod);
    float inner = step(0.004, dot(p - mid, nr) + EARCUP * u[U_BODY2].y * (1.0 - eu) * (1.0 - min(abs(w), 1.0)))
        * (1.0 - smoothstep(0.76, 0.88, abs(w))) * (1.0 - smoothstep(0.84, 0.92, eu));
    return lerp(ec, u[U_EARIN].rgb, inner);
}

// How far a point on a round end is from the start of the bone: 0 is the rim, 1 the very end.
float capAt(float3 p, float3 a, float3 b) { return saturate(dot(normalize(a - p), normalize(b - a))); }

float3 material(float3 p, float px) {
    float lod = max(0.0, log2(px * 800.0) - 0.6);
    float us, dT = dSpine(p, us);
    // On the round ends of rump and chest us would be the same everywhere. The margins of the texture (Coat.Margins) tell
    // their top, bottom and sides apart, so the brush can paint there.
    if (us <= 0.0) us = -0.015 - 0.07 * capAt(p, u[U_SPINE].xyz, u[U_SPINE + 1].xyz);
    else if (us == 1.0) us = 1.605 - 0.09 * (0.5 + 0.5 * dot(normalize(p - u[U_SPINE + 2].xyz), normalize(u[U_HEAD].xyz - u[U_SPINE + 2].xyz)));
    // Torso: u runs along the spine (0 rump, 1 shoulders, 1.4 back of the head), v around the body (0 back, +90 left, 180 belly).
    float3 a = us < 0.5 ? u[U_SPINE].xyz : (us < 1.0 ? u[U_SPINE + 1].xyz : u[U_SPINE + 2].xyz);
    float3 b = us < 0.5 ? u[U_SPINE + 1].xyz : (us < 1.0 ? u[U_SPINE + 2].xyz : u[U_HEAD].xyz);
    float3 ax = normalize(b - a + float3(1e-4, 0, 0));
    float3 up = normalize(cross(ax, float3(0, 1, 0))), lf = cross(up, ax);
    float3 r = p - a;
    r -= ax * dot(r, ax);
    float3 c = coat(0, float2(us, atan2(dot(r, lf), dot(r, up)) * DEGREES), lod);

    float bl = 1e9, bu = 0;
    int bi = 0;
    [loop] for (int i = 0; i < 4; i++) {
        float t, d = dLeg(p, i, t);
        if (d < bl) { bl = d; bu = t; bi = i; }
    }
    if (bl < dT + 0.02) {
        int o = U_LEG + bi * 3, lower = bu > 0.5 ? 1 : 0;
        float3 s = u[o + lower].xyz, k = u[o + lower + 1].xyz, d = normalize(k - s), q = p - s;
        q -= d * dot(q, d);
        float side = (bi & 1) == 0 ? 1.0 : -1.0;
        // The same for the tops of the legs and the paws.
        if (bu <= 0.0) bu = -0.015 - 0.07 * capAt(p, u[o].xyz, u[o + 1].xyz);
        else if (bu >= 1.0) bu = 1.015 + 0.07 * (0.5 + 0.5 * dot(normalize(p - u[o + 2].xyz - float3(0.022, 0, -0.002) * u[U_BODY].w), d));
        else bu = clamp(bu, 0.01, 0.99);
        float3 lc = coat(2 + bi, float2(bu, atan2(q.x, q.y * side) * DEGREES), lod);
        c = lerp(c, lc, smoothstep(-0.006, 0.006, dT - bl));
    }
    float tu, tl = dTail(p, tu);
    if (tl < min(dT, bl) + 0.02) c = lerp(c, coat(6, float2(tu, 0), lod), smoothstep(-0.006, 0.006, min(dT, bl) - tl));

    float3 q = toHead(p);
    float dh = dSkull(q) * u[U_BODY].x, de0 = dEar(p, 0), de1 = dEar(p, 1), de = min(de0, de1);
    float body = min(min(dT, bl), tl);
    if (min(dh, de) < body + 0.01) {
        float3 dir = normalize(q);
        float3 hc = coat(1, float2(atan2(dir.y, dir.x), asin(clamp(dir.z, -1.0, 1.0))) * DEGREES, lod);
        if (q.x > 0.02 && de > 0.004) hc = face(hc, q, px / u[U_BODY].x);
        if (de < dh + 0.01) hc = lerp(hc, earColour(p, de0 < de1 ? 0 : 1, lod), smoothstep(-0.008, 0.004, dh - de));
        c = lerp(c, hc, smoothstep(-0.006, 0.004, body - min(dh, de)));
    }
    return c;
}

float4 PMain(float4 position : SV_Position) : SV_Target {
    float2 px = position.xy;
    float upp = u[U_VIEW].z, sb = u[U_CAM].x, cb = u[U_CAM].y;
    float2 s = float2((px.x - u[U_VIEW].x * 0.5) * upp, -(px.y - u[U_VIEW].y * 0.5) * upp) + u[U_CAM].zw;
    float3 X = u[U_EX].xyz, Y = u[U_EY].xyz, Z = u[U_EZ].xyz, T = u[U_T].xyz;
    float3 vup = Y * sb + Z * cb, fwd = Y * cb - Z * sb;
    float3 ro = X * s.x + vup * s.y + T - fwd * 2.2;

    float t = 0, prev = 1e9, m = 1e9, tm = 0, edge = 1e9;
    bool falling = false, hit = false;
    [loop] for (int i = 0; i < 72; i++) {
        if (t >= 4.6) break;
        float d = mapD(ro + fwd * t);
        if (d < 0.0012) { hit = true; break; }
        if (d < m) { m = d; tm = t; }
        if (d < prev) falling = true;
        else if (falling) { edge = min(edge, prev); falling = false; }
        prev = d;
        t += max(d * 0.85, 0.003);
    }
    float ink = u[U_EX].w, border = u[U_EY].w;
    float3 inkC = u[U_INK].rgb;

    [branch] if (hit) {
        float3 p = ro + fwd * t;
        float2 e = float2(1, -1) * 0.0025;
        float3 N = normalize(e.xyy * mapD(p + e.xyy) + e.yyx * mapD(p + e.yyx) + e.yxy * mapD(p + e.yxy) + e.xxx * mapD(p + e.xxx));
        float3 L = normalize(X * -0.45 + Y * -0.55 + Z * 0.80);
        float3 c = material(p, upp);
        float lum = dot(c, float3(0.3, 0.6, 0.1)), nl = dot(N, L);
        c *= lerp(float3(0.80, 0.79, 0.86), float3(1, 1, 1), smoothstep(-0.20, 0.10, nl));
        c += (1.0 - lum) * 0.085 * smoothstep(0.35, 0.95, nl);
        c = lerp(c, lerp(inkC, c, 0.10), 1.0 - smoothstep(ink * 0.75 - upp * 0.5, ink * 0.75 + upp * 0.5, edge));
        return float4(c, 1);
    }
    // Missed: the outline (a dark line and a white edge, like a sticker) and the shadow on the ground.
    float total = ink + border, a = 0;
    float3 c = float3(1, 1, 1);
    [branch] if (m < total + upp * 2.0) {
        float w = max(m, upp);
        [loop] for (int j = 0; j < 5; j++) {
            float d1 = mapD(ro + fwd * (tm - w)), d2 = mapD(ro + fwd * (tm + w));
            if (d1 < m) { m = d1; tm -= w; }
            else if (d2 < m) { m = d2; tm += w; }
            w *= 0.5;
        }
        a = 1.0 - smoothstep(total - upp * 0.5, total + upp * 0.5, m);
        c = lerp(inkC, float3(1, 1, 1), smoothstep(ink - upp * 0.5, ink + upp * 0.5, m));
        [branch] if (m < upp) c = lerp(material(ro + fwd * tm, upp), c, saturate(m / upp));
    }
    float sh = 0;
    [branch] if (a < 0.999) {
        // Where the ray meets the ground
        float3 g = X * s.x + Y * (s.y / sb) + Z * 0.07 + T;
        sh = u[U_EZ].w * (1.0 - smoothstep(-0.03, 0.17, mapD(g)));
    }
    return float4(c * a, a + sh * (1.0 - a));
}
