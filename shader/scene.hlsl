// The Halo scene: one full-screen pixel shader. Used by the sign-in screen and by the greeting, so both are one picture.
cbuffer C : register(b0)
{
    float4 S;   // w, h, time, far (ring units to the farthest corner)
    float4 G;   // cx, cy, R, horizon (pixels)
    float4 A;   // intro, portal, last dissolve, strength of the words
    float4 B;   // name time, name strength, weather, whole strength
    float4 M;   // parallax x y, number of glass panels, sweep of light over the words
    float4 nb;  // rectangle of the name: x, y, w, h
    float4 c0, c1, c2, c3;   // sky: top (a: aurora), middle (a: stars), low, glow at the horizon
    float4 box[3];
    float4 E;   // how dark everything is, how far the ring has shrunk, how dark the sky is
    float4 P;   // the part of the ring that is lit, from the top clockwise (below 0: all of it, the way it always was), its turn, a wave of light running outwards, a line of light through the middle
}
cbuffer I : register(b1) { float4 K; }   // a weather sign: kind, time, strength, pixels
Texture2D T : register(t0); Texture2D N : register(t1); SamplerState L : register(s0);
void VS(uint i : SV_VertexID, out float4 p : SV_Position, out float2 uv : TEXCOORD0) { uv = float2((i << 1) & 2, i & 2); p = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1); }

float sq(float x) { return x * x; }
float h1(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float2 h2(float2 p) { float3 q = frac(p.xyx * float3(.1031, .1030, .0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }
float vn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h1(i), h1(i + float2(1, 0)), f.x), lerp(h1(i + float2(0, 1)), h1(i + 1), f.x), f.y); }
float fbm(float2 p) { float v = 0, a = .5; for (int i = 0; i < 4; i++) { v += a * vn(p); p = p * 2.03 + 17.1; a *= .5; } return v; }
float2 turn(float2 p, float a) { float s = sin(a), c = cos(a); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }

float3 stars(float2 p, float scale, float t, float px)
{
    float2 g = p * scale, i = floor(g), r = h2(i + 3.7); float on = step(.72, h1(i + 9.1));
    float2 d = (frac(g) - .2 - .6 * r) / scale; float s = lerp(.7, 1.7, r.x * r.x) * px;
    float tw = .55 + .45 * sin(t * (.6 + 2.2 * r.y) + r.x * 40); float3 tint = lerp(float3(.72, .82, 1), float3(1, .86, .74), r.y); float q = dot(d, d) / (s * s);
    return on * tw * tint * (exp(-q * .9) + .10 * exp(-q * .06)) * (.25 + .75 * r.x);
}
float ridge(float x, float seed) { return vn(float2(x * 1.3 + seed, 1)) * .55 + vn(float2(x * 3.7 + seed, 4)) * .27 + vn(float2(x * 9 + seed, 7)) * .12 + vn(float2(x * 23 + seed, 9)) * .05; }

// p: ring units, centre (0,0), y down. hz: height of the horizon.
// soft: how blurred the ring is (its reflection, or behind glass)
float3 sky(float2 p, float hz, float t, float R, float frost, float soft, bool wet)
{
    float up = saturate((hz - p.y) / (hz + 1.25)), l = length(p), px = 1.1 / G.z;
    float3 c = lerp(c2.rgb, c1.rgb, smoothstep(0, .42, up)); c = lerp(c, c0.rgb, smoothstep(.3, 1, up));
    c += c3.rgb * exp(-up * 9) * .55 * (.55 + .45 * exp(-p.x * p.x * .7));
    // aurora: three curtains of light that fold slowly
    float3 au = 0; float show = smoothstep(.15, 1, A.x) * c0.a;
    for (int k = 0; k < 3; k++)
    {
        float f = k, x = p.x * (.75 + f * .22) + f * 5.3, w = fbm(float2(x * .8 + t * .021 * (1 + f * .4), t * .03 + f * 9));
        float y = -.62 + f * .20 + (w - .5) * 1.15 + sin(x * 1.1 + t * .07) * .10, d = y - p.y;
        float rays = .35 + .65 * vn(float2(x * 11 + w * 7 + t * .10, f * 3 + t * .05)) * (.6 + .4 * vn(float2(x * 31 - t * .22, f)));
        float s = d > 0 ? exp(-d * (2.1 + f)) : exp(d * 16);
        float3 tone = lerp(float3(.12, .95, .72), float3(.48, .36, 1), saturate(d * 1.5 + f * .18)); tone = lerp(tone, float3(1, .42, .62), saturate(d * .9 - .55));
        au += tone * s * rays * smoothstep(.22, .62, w) * (.42 - .08 * f);
    }
    c += au * show * smoothstep(.02, .28, up);
    // stars turn slowly around the ring, near ones faster than far ones; now and then one falls
    float night = c1.a * (1 - .85 * frost) * smoothstep(.02, .35, up) * smoothstep(0, .5, A.x);
    if (night > .01 && !wet)
    {
        c += night * (stars(turn(p, t * .0016) + M.xy * .4, 15, t, px * .75) * .55 + stars(turn(p, t * .0032) + M.xy + 7, 7, t, px * 1.15) * 1.2);
        float slot = floor(t / 47), z = frac(t / 47) * 47; float2 h = h2(slot + float2(2, 8));
        if (z < 1.1) { float2 dir = normalize(float2(1, .38)), v = p - float2(lerp(-1.6, 1.2, h.x), lerp(-1.1, -.5, h.y)) - dir * z * 1.3; float along = dot(v, -dir), off = dot(v, float2(-dir.y, dir.x)); c += night * float3(.8, .9, 1) * exp(-off * off / (px * px * 2)) * smoothstep(0, .02, along) * exp(-max(along, 0) * 7) * sin(z / 1.1 * 3.14) * 1.4; }
    }
    c *= 1 - E.z;
    // the ring: a line of living light with a spark that travels along it
    bool count = P.x >= 0; float ang = atan2(p.y, p.x), sp = count ? P.y - 1.5708 + P.x * 6.2832 : -.9 + t * .16, back = frac((sp - ang) / 6.2832); float2 way = p / max(l, .001);
    float beyond = max(0, abs(frac((ang + .9) / 6.2832 + .5) - .5) * 6.2832 - A.x * 3.3) * min(l, 1.2), drawn = smoothstep(0, .12, A.x);   // while it is being drawn: how far past its end
    if (count) { float aa = frac((ang + 1.5708 - P.y) / 6.2832); beyond = aa > P.x ? min(aa - P.x, 1 - aa) * 6.2832 * min(l, 1.2) : 0; }
    float wob = (vn(way * 2.6 + float2(20, t * .35)) - .5) * .006, d1 = l - R + wob, ad = sqrt(d1 * d1 + beyond * beyond);
    float side = saturate(dot(way, float2(.622, .783)) * .5 + .5); float3 tone1 = lerp(float3(.80, .90, 1), float3(1, .66, .46), smoothstep(.55, 1, side)); tone1 = lerp(tone1, float3(.62, .66, 1), smoothstep(.45, 0, side) * .5);
    float near_ = exp(-ad * 5), live = .72 + .28 * vn(way * 4.2 + t * .4) + 1.5 * exp(-min(back * 9, (1 - back) * 70)) * near_ * near_;
    float core = exp(-ad * ad / (px * px * (count ? 16 : 5) * (1 + soft * soft))) / (1 + soft * .22), glow = .0105 / (ad + .010 + soft * .0022) * exp(-ad * 3.1), wide = exp(-ad * 3.4) * .07;
    c += drawn * live * tone1 * (core * 1.5 + glow * .62 + wide);
    if (count) { c *= 1 - .20 * smoothstep(R, R - .3, l) * drawn; c += drawn * lerp(c2.rgb, 1, .55) * (exp(-d1 * d1 / (px * px * 9)) * .15 + .0011 / (abs(d1) + .012)); }   // the way it still has to go
    float2 s0 = float2(cos(sp), sin(sp)) * R; float sd = length(p - s0);
    c += smoothstep(.1, .8, A.x) * float3(.92, .96, 1) * (exp(-sd * sd * 2600) * 1.6 + .0035 / (sd * sd + .0035) * .32 * exp(-sd * 5) + exp(-abs(p.y - s0.y) * 300) * exp(-abs(p.x - s0.x) * 9) * .25);
    if (P.z > 0 && P.z < 1) { float at_ = l - lerp(.1, S.w + .5, P.z); c += sq(1 - P.z) * (exp(-at_ * at_ * 90) * .20 + exp(-at_ * at_ * 1600) * .55) * float3(.66, .80, 1); }
    if (P.w > 0) c += P.w * (float3(.90, .95, 1) * exp(-abs(p.y) * (1 - .4 * exp(-abs(p.x) * 6)) * 210) * exp(-abs(p.x) * 1.5) * 1.8 + float3(.55, .68, 1) * exp(-abs(p.y) * 14) * exp(-abs(p.x) * 2.2) * .16);
    c *= lerp(1, .74, smoothstep(R, R - .55, l) * (1 - A.y));   // quiet inside: the time stands here
    // two mountain ranges in the haze
    float m1 = hz - .035 - .20 * pow(ridge(p.x * .8 + M.x * .5, 3.1), 1.6) * smoothstep(.1, 1.3, abs(p.x) + .35), m2 = hz - .008 - .16 * pow(ridge(p.x * 1.2 + M.x, 11.7), 1.7) * smoothstep(.25, 1.5, abs(p.x) + .25);
    float3 far = lerp(c2.rgb, c1.rgb, .5) * .62 * (1 - E.z), near = lerp(c1.rgb, c0.rgb, .3) * .42 * (1 - E.z); float lit = exp(-ad * 5) * .10 * drawn;
    c = lerp(c, far + tone1 * lit, smoothstep(-px, px, p.y - m1) * .93); c = lerp(c, near + tone1 * lit * .5 + c2.rgb * .22 * (1 - E.z) * smoothstep(m2, hz, p.y), smoothstep(-px, px, p.y - m2));
    return c;
}
float rbox(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, q.y), 0) - r; }

float4 PS(float4 pos : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float2 at = pos.xy; float t = S.z, hz = (G.w - G.y) / G.z, ui = A.w, portal = A.y, R = (1 + portal * portal * (S.w + .3)) * (1 - E.y), px = 1 / G.z;
    float2 p0 = (at - G.xy) / G.z; float l0 = length(p0);
    // the last dissolve: the picture breaks into cells that shrink to stars, from the middle outwards
    float cellA = 1; float3 spark = 0;
    if (A.z > 0)
    {
        float2 g = p0 * 21, gi = floor(g), away = normalize(p0 + 1e-4); cellA = 0;
        [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 id = gi + float2(x, y), cc = id + .15 + .7 * h2(id); float r = h1(id + 5), life = saturate((A.z * (S.w + 1.6) - length(cc) / 21 - r * .42) / 1.05);
            float2 d2 = g - cc - (away * .32 + float2(-away.y, away.x) * (r - .4) * .3) * life * life; float d = length(d2), size = 1.15 * pow(1 - life, 1.6);
            cellA = max(cellA, life <= 0 ? step(d, 1.5) : life > .99 ? 0 : smoothstep(size, size * lerp(.95, .35, min(life * 4, 1)), d)); float fire = life * (1 - life) * 4; float3 hue = lerp(float3(.70, .86, 1), r > .72 ? float3(1, .74, .52) : float3(.68, .62, 1), smoothstep(.4, .7, r));
            spark += hue * fire * (exp(-d * d * (14 + 60 * life)) * (.35 + 1.1 * r * r) + exp(-d * d * 3) * .10); if (r > .90) spark += hue * fire * (exp(-abs(d2.x) * 40 - abs(d2.y) * 3.2) + exp(-abs(d2.y) * 40 - abs(d2.x) * 3.2)) * .8;
        }
    }
    // glass: bends what is behind it at the edge
    float rim = 0, shade = 0, inside = 0; float2 warp = 0;
    [unroll] for (int i = 0; i < 3; i++) if (i < M.z)
    {
        float2 q = at - box[i].xy, b = box[i].zw; float d = rbox(q, b, 30);
        if (d < 60)
        {
            float2 nrm = float2(rbox(q + float2(1, 0), b, 30) - rbox(q - float2(1, 0), b, 30), rbox(q + float2(0, 1), b, 30) - rbox(q - float2(0, 1), b, 30)); nrm /= max(length(nrm), .001);
            float edge = saturate(1 + d / 26), mask = smoothstep(.8, -.8, d); inside = max(inside, mask); warp += -nrm * edge * edge * edge * 34 * mask;
            float f = abs(dot(nrm, normalize(normalize(G.xy - at) + float2(0, -.6)))); rim += exp(-sq(d + 1.1) * .9) * (.20 + .80 * f * f * f) + exp(-sq(d + 3) * .03) * .07; shade = max(shade, (1 - mask) * exp(-max(d, 0) * .075) * .34);
        }
    }
    float frost = inside * ui; float2 p = p0 + warp * ui * px; float3 c;
    if (p.y <= hz) c = sky(p, hz, t, R, frost, frost * 5, false);
    else
    {
        float dy = p.y - hz, z = .10 / (dy + .012), n = vn(float2(p.x * (5 + 14 * z), z * 26 - t * .55)) + .5 * vn(float2(p.x * (11 + 26 * z) + 40, z * 57 - t * .9)) - .75, amp = (.012 + dy * .075) * smoothstep(0, .10, dy);
        float2 m = float2(p.x + n * amp * 1.5, min(hz - dy * .97 + n * amp * 2.6 - .004, hz - .002)); c = sky(m, hz, t, R, 1, 3 + dy * 13 + frost * 12, true); c = c * lerp(.80, .30, smoothstep(0, 1.1, dy)) + c0.rgb * .10 * (1 - E.z);
        float gl = vn(float2(p.x * (30 + 70 * z), z * 150 - t * 1.7)), path = exp(-sq(abs(p.x) - .74 - dy * .12) * 26);
        c += pow(saturate(gl * n * 2.2 + .1), 4) * (.10 + path * 1.3) * lerp(float3(.75, .86, 1), float3(1, .72, .52), smoothstep(-.2, .6, p.x)) * smoothstep(0, .8, A.x) * (1 - E.z) * (1 - portal) * (1 - frost) * exp(-dy * 3.6); c += c3.rgb * exp(-dy * 55) * .16 * (1 - E.z);
    }
    // the weather outside is also the weather in the picture
    float w = E.z > 0 ? 0 : B.z;
    if (w > 1.5 && w < 4.5)
    {
        bool snow = w > 2.5 && w < 3.5;
        [unroll] for (int k = 0; k < 2; k++)
        {
            float2 q = p0; q.x += snow ? sin(p0.y * 3 + t * .4 + k) * .03 : p0.y * .10; q.y *= snow ? 1 : .085; q.y -= t * (snow ? .055 + .03 * k : .17 + .05 * k);
            float2 g = q * (snow ? 26 - k * 9 : 46 - k * 16), id = floor(g), d = frac(g) - .2 - .6 * h2(id + k * 31);
            c += (snow ? smoothstep(.09, .02, length(d)) * .34 : exp(-d.x * d.x * 900) * smoothstep(.5, 0, abs(d.y)) * .13) * step(.55, h1(id + 77 * k)) * float3(.8, .9, 1) * A.x * (1 - frost * .8);
        }
    }
    if (w > 3.5 && w < 4.5) { float sl = floor(t / 7), z = frac(t / 7) * 7; float fl = z < .5 ? exp(-z * 9) + .7 * exp(-sq((z - .22) * 16)) : 0; c += fl * h1(sl) * float3(.28, .32, .50) * exp(-abs(p0.y - hz + .4) * 1.4); }
    if (w > 4.5) c = lerp(c, c2.rgb * .9 + .12, fbm(float2(p0.x * .9 + t * .03, p0.y * 2.4)) * exp(-abs(p0.y - hz) * 2.2) * .7);
    c *= 1 - shade * ui; c = lerp(c, c * .56 + float3(.035, .042, .070), frost); c += rim * ui * float3(.80, .89, 1) * .62;
    float2 v = at / S.xy - .5; c *= 1 - dot(v, v) * .55; c = 1 - exp(-c * 1.32);
    // words
    if (ui > 0)
    {
        float2 q = at / S.xy; float sweep = M.w, shown = sweep >= 1 ? 1 : smoothstep(0, .16, sweep * 1.35 - q.x - .05), head = sweep >= 1 ? 0 : exp(-sq((q.x - sweep * 1.35 + .13) * 16));
        float4 k = T.SampleLevel(L, q, 0); float g = (T.SampleLevel(L, q, 4.5).a + T.SampleLevel(L, q, 6).a) * .5, a = ui * shown;
        c = c * (1 - k.a * a) + k.rgb * a; c += g * a * (.10 + head * .9) * float3(.62, .76, 1) * (1 - k.a * .8);
    }
    if (B.y > 0)
    {
        float2 q = (at - nb.xy) / nb.zw;
        if (all(q > 0) && all(q < 1))
        {
            float4 k = N.SampleLevel(L, q, 0); float s = B.x, tm = k.b, on = step(.002, tm) * step(tm, s), edge = k.g * on, hot = k.g * on * exp(-max(s - tm, 0) * 20), fill = smoothstep(.22, .62, s * 1.25 - q.x * .75 - .05);
            float g1 = N.SampleLevel(L, q, 3).g, g2 = N.SampleLevel(L, q, 5).r, rev = smoothstep(0, .1, s * 1.12 - q.x * .55 - .02); float3 tone = lerp(float3(.86, .93, 1), float3(1, .80, .66), smoothstep(.25, 1, q.x));
            c = lerp(c, tone * .98 + .02, k.r * fill * B.y); c += B.y * (tone * edge * (.75 - .60 * fill) + float3(1, .97, .92) * hot * 1.6 + tone * rev * (g1 * .32 * (1.6 - fill) + g2 * (.22 + .28 * (1 - fill))));
        }
    }
    c *= 1 - E.x;
    c += (h1(at + frac(t) * 61) - .5) / 255 * 1.5;   // no bands in the dark
    float alpha = 1; float3 add = 0;
    if (portal > 0)
    {
        float open = smoothstep(0, .30, portal), n = (fbm(float2(abs(atan2(p0.y, p0.x)) * 3, l0 * 2 - t)) - .5) * .16;
        float hole = smoothstep(R + .012, R - .012 - .30 * (1 - open), l0 + n * (1 - portal)) * open, rd = abs(l0 - R);
        alpha = 1 - hole; add = float3(.80, .90, 1) * (exp(-rd * 22) * .55 + exp(-rd * rd * 9000) * .8) * smoothstep(0, .12, portal) * hole;
    }
    alpha *= cellA; float3 o = saturate(c) * alpha + add * cellA + spark; alpha = max(alpha, max(o.r, max(o.g, o.b)));
    return float4(saturate(o), saturate(alpha)) * B.w;
}

// ---- one animated weather sign per small rectangle: 0 sun, 1 moon, 2 partly, 3 partly at night, 4 cloud, 5 fog, 6 rain, 7 snow, 8 storm
float cap(float2 p, float2 a, float2 b, float r) { float2 q = p - a, d = b - a; return length(q - d * saturate(dot(q, d) / dot(d, d))) - r; }
float cloud(float2 p) { float d = length(p - float2(-.30, .10)) - .24; d = min(d, length(p - float2(.02, -.08)) - .34); d = min(d, length(p - float2(.36, .08)) - .26); return min(d, rbox(p - float2(.03, .20), float2(.56, .15), .15)); }
void over(inout float4 o, float3 c, float a) { o = float4(c * a, a) + o * (1 - a); }
float4 PSI(float4 pos : SV_Position, float2 uv : TEXCOORD0) : SV_Target
{
    float2 p = uv * 2 - 1; float t = K.y, e = 1.6 / K.w; float4 o = 0; int k = (int)(K.x + .5); int i;
    if (k == 0 || k == 2)
    {
        float z = k == 2 ? .68 : 1, es = e / z; float2 q = (p - (k == 2 ? float2(.30, -.30) : float2(0, 0))) / z; float r = length(q), a = atan2(q.y, q.x) + t * .22, seg = 6.2832 / 10, b = (frac(a / seg) - .5) * seg;
        float ray = cap(float2(cos(b), sin(b)) * r, float2(.60, 0), float2(.80 + .06 * sin(t * 1.6 + floor(a / seg) * 2.4), 0), .042);
        o = float4(float3(1, .70, .32) * exp(-max(r - .3, 0) * 4.2) * .34 * smoothstep(1, .7, r), 0); over(o, float3(1, .80, .44), smoothstep(es, -es, ray)); over(o, lerp(float3(1, .88, .50), float3(1, .62, .28), saturate(q.y + .5)), smoothstep(es, -es, r - .42));
    }
    if (k == 1 || k == 3)
    {
        float z = k == 3 ? .70 : 1, es = e / z; float2 q = (p - (k == 3 ? float2(.28, -.30) : float2(0, 0))) / z; float r = length(q), d = max(r - .56, -(length(q - float2(.27 + sin(t * .6) * .03, -.20)) - .50));
        o = float4(float3(.6, .7, 1) * exp(-max(r - .4, 0) * 4) * .20 * smoothstep(1, .7, r), 0); over(o, lerp(float3(.96, .97, 1), float3(.70, .78, 1), saturate(q.y + .5)), smoothstep(es, -es, d));
        float2 s = q - float2(.62, -.50); over(o, 1, exp(-dot(s, s) * 900) * (.5 + .5 * sin(t * 2))); s = q - float2(.36, -.02); over(o, 1, exp(-dot(s, s) * 900) * (.5 + .5 * sin(t * 2 + 2.5)));
    }
    if (k >= 2)
    {
        float2 q = p - float2(sin(t * .55) * .035, k <= 4 ? .12 : -.18); if (k == 2 || k == 3) q = (q + float2(.10, -.14)) / .86;
        if (k == 6 || k == 8) [unroll] for (i = 0; i < 4; i++) { float f = frac(t * 1.15 + i * .37); float2 s = float2(-.38 + i * .25 - f * .08, .22 + f * .62); over(o, float3(.45, .74, 1), smoothstep(e, -e, cap(p, s, s + float2(-.035, .15), .034)) * sin(f * 3.14)); }
        if (k == 7) [unroll] for (i = 0; i < 4; i++) { float f = frac(t * .38 + i * .29); float2 s = p - float2(-.38 + i * .25 + sin(t * 1.4 + i * 2) * .05, .25 + f * .62); over(o, 1, smoothstep(e, -e, length(s) - .066 - .018 * cos((atan2(s.y, s.x) + t) * 6)) * sin(f * 3.14)); }
        if (k == 4) over(o, float3(.52, .60, .78), smoothstep(e * 1.6, -e * 1.6, cloud((p - float2(.26 - sin(t * .4) * .06, -.20)) / .62)) * .85);
        if (k == 5) [unroll] for (i = 0; i < 3; i++) { float x = sin(t * .7 + i * 1.9) * .10; over(o, float3(.80, .86, .96), smoothstep(e, -e, cap(p, float2(-.48 + x + i * .06, .34 + i * .19), float2(.46 + x - i * .08, .34 + i * .19), .036)) * (.9 - .2 * i)); }
        over(o, lerp(float3(1, 1, 1), float3(.66, .74, .90), saturate(q.y * 1.5 + .42)) * (k == 8 ? .62 : k == 6 ? .84 : 1), smoothstep(e, -e, cloud(q)));
        if (k == 8) { float2 b = p - float2(.04, .34); float z = min(cap(b, float2(.08, -.24), float2(-.08, .06), .040), min(cap(b, float2(-.08, .06), float2(.08, .05), .040), cap(b, float2(.08, .05), float2(-.06, .40), .034))), fl = .45 + .55 * step(.5, frac(t * .43)) * step(.3, frac(t * 3.1)); o.rgb += float3(1, .8, .35) * exp(-max(z, 0) * 14) * .35 * fl; over(o, float3(1, .86, .40), smoothstep(e, -e, z) * fl); }
    }
    return saturate(o) * K.z;
}
