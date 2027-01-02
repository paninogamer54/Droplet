// Le lettere che diventano luce: quelle vecchie si accendono e si sciolgono, quelle nuove si formano al loro posto. Diventa LetterGlow.ps
sampler2D Carta : register(s0);   // dove si puo' coprire col colore della pagina: r adesso, g dopo; b l'alone largo del testo di prima
sampler2D Prima : register(s1);   // il testo di prima: r le lettere, g le stesse sfocate, b a che punto della lettura si e'
sampler2D Dopo : register(s2);    // il testo nuovo, uguale
float4 Area : register(c0);       // un pixel, quanto e' alta rispetto a larga, tempo
float4 Stato : register(c1);      // quanto colore, quanto e' comparsa, a che punto e' la trasformazione (meno di zero: non e' iniziata), quanto si vede tutto
float4 Foglio : register(c2);     // il colore della pagina, e se e' uno solo
float4 InchiostroA : register(c3);
float4 InchiostroB : register(c4); // l'ultimo numero: c'e' il testo nuovo
float4 Onda : register(c5);       // larghezza dell'onda, dov'e' la cresta, pagina chiara

float soft(float a, float b, float v) { v = saturate((v - a) / (b - a)); return v * v * (3 - 2 * v); }
float3 flow(float2 p)
{
    float t = Area.w; float3 c = 0; float n = 1e-3; p.y *= Area.z;
    float2 m = float2(.5, .5 * Area.z), r = float2(.52, .5 * Area.z + .05);
    #define MACCHIA(R, G, B, A, F, S) { float2 d = p - m - r * float2(cos(t * F + A), sin(t * S + A * 1.7)); float q = 1 / (1 + 22 * dot(d, d)); q *= q; n += q; c += q * float3(R, G, B); }
    MACCHIA(.44, .22, 1, 0, .9, .7)
    MACCHIA(.95, .16, .56, 1.26, 1.05, .8)
    MACCHIA(1, .44, .08, 2.51, .8, 1.0)
    MACCHIA(1, .68, .05, 3.77, 1.1, .75)
    MACCHIA(.13, .46, 1, 5.03, .95, .9)
    c /= n; float hi = max(c.r, max(c.g, c.b)), lo = min(c.r, min(c.g, c.b)); // due colori opposti si mischierebbero in un grigio: si tengono vivi
    return lerp(float3(.86, .24, .72), lerp(c, (c - lo) / max(hi - lo, .06) * float3(1, .86, 1) * .96, .62), soft(.10, .42, hi - lo)); // dove si annullano si passa dal rosa
}
float4 over(float4 low, float3 c, float a) { a = saturate(a); return float4(lerp(low.rgb, c, a), a + low.a * (1 - a)); }

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float sa = tex2D(Prima, uv).b, sb = tex2D(Dopo, uv).b, W = Onda.x;
    float a = Stato.z < 0 ? 0 : saturate((Stato.z * (1 + W) - sa) / W), b = Stato.z < 0 ? 0 : saturate((Stato.z * (1 + W) - sb) / W);
    float lit = soft(0, 1, (Stato.y * 1.45 - sa) / .45), on = Stato.x * lit, crest = exp(-(sa - Onda.y) * (sa - Onda.y) * 120) * on;
    float3 col = flow(uv), glow = lerp(min(1, col * 1.15 + .18), lerp(col, 1, .22), Onda.z); col = lerp(min(1, col * 1.1 + .24), col, Onda.z);

    // Prima: la cresta solleva appena le lettere; poi si sfocano, salgono e svaniscono
    float2 g = tex2D(Prima, uv + float2(0, (1.7 * crest + 5 * a * a) * Area.y)).rg;
    float gone = 1 - soft(.18, .62, a), oldA = lerp(g.r, g.g * 1.15, soft(0, .5, a)) * gone;
    float wide = tex2D(Carta, uv).b, oldGlow = (g.g * .28 + wide * .62) * (.72 + .7 * crest + .8 * soft(0, .35, a)) * max(on, soft(0, .3, a)) * gone;
    // Dopo: una nebbia di colore che sale da sotto, si stringe in lettere e prende l'inchiostro della pagina
    float form = soft(.34, .86, b); float2 h = tex2D(Dopo, uv - float2(0, 4 * (1 - form) * (1 - form) * Area.y)).rg;
    float newA = lerp(h.g * 1.1, h.r, form) * soft(.28, .6, b) * InchiostroB.w, newGlow = h.g * .95 * soft(.28, .5, b) * (1 - soft(.62, 1, b)) * InchiostroB.w;

    float3 paper = tex2D(Carta, uv).rgb; float sheet = max(paper.r, paper.g) * Foglio.w;
    if (InchiostroB.w < .5) sheet *= gone;
    float4 o = float4(Foglio.rgb * sheet, sheet); o.rgb = sheet > 0 ? o.rgb / max(sheet, 1e-3) : Foglio.rgb;
    o.a = sheet; o = float4(o.rgb, o.a);
    // Somma dei livelli, dal basso: luce, lettere
    float l = saturate(oldGlow + newGlow) * .74; float4 r = float4(o.rgb * o.a, o.a);
    r = float4(r.rgb * (1 - l) + glow * l, l + r.a * (1 - l));
    float3 ca = lerp(InchiostroA.rgb, col, max(on, soft(0, .2, a))), cb = lerp(col, InchiostroB.rgb, soft(.66, 1, b));
    oldA = saturate(oldA * (Foglio.w > .5 ? 1 : 1.5)); r = float4(r.rgb * (1 - oldA) + ca * oldA, oldA + r.a * (1 - oldA));
    newA = saturate(newA); r = float4(r.rgb * (1 - newA) + cb * newA, newA + r.a * (1 - newA));
    return r * Stato.w;
}
