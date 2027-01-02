// Il vetro della notch. Una sola passata: forma, rifrazione sul bordo, sfocatura, sfumatura nel nero, riflesso e ombra.
// Si compila con compile-shader.py e diventa GlassEffect.ps
sampler2D Vivo : register(s0);    // quello che c'e' dietro
sampler2D Nebbia : register(s1);  // lo stesso, gia' sfocato
float4 Area : register(c0);       // larghezza, altezza, un pixel, ombra
float4 Forma : register(c1);      // meta' larghezza, altezza, raggio in basso, raccordo in alto
float4 GocciaA : register(c2);    // centro x, centro y, meta' larghezza, meta' altezza
float4 GocciaB : register(c3);
float4 GocciaC : register(c5);
float4 Tocco : register(c6);      // dov'e' il mouse su una goccia, quanta luce, quanto larga
float4 Colore : register(c7);     // quanto e' libera e spessa la goccia; di quanti pixel cede il vetro sotto il dito (ultimo numero)
float4 Tinta : register(c8);      // quanto e' scelto ognuno dei tre pulsanti, e quanto si vedono
float4 Sotto : register(c9);      // il pulsante che si sta toccando: centro e meta' larghezza, centro e meta' altezza
float4 Lastra : register(c10);    // dove sta, nello sfondo letto, quello che c'e' dietro: scala e spostamento
float4 Posto : register(c11);     // dove sta la notch rispetto al centro, quanto sono scure le gocce, dov'e' il bordo dello schermo, quanto velare cio' che sta dietro
float4 Raggi : register(c12);     // gli angoli delle tre gocce
float4 Volo : register(c13);      // staccata dal bordo (1) e dov'e' il suo lato alto; una finestra, che e' vetro anche di fianco alla notch (1)
float4 Luce : register(c4);       // quanto vetro, da dove comincia, quanto si attira la goccia, quanto sono vetro le gocce

float box(float2 p, float2 b, float r)
{
    float2 q = abs(p) - b + r, m = max(q, 0);
    return min(max(q.x, q.y), 0) + sqrt(dot(m, m) + 1e-6) - r;
}
float melt(float a, float b, float k) { float h = max(k - abs(a - b), 0) / k; return min(a, b) - h * h * k * .25; }
float scene(float2 p)
{
    float top = Volo.x > 0 ? Volo.y : -1000, a = box(p - float2(Posto.x, (Forma.y + top) * .5), float2(Forma.x, (Forma.y - top) * .5), Forma.z);
    float2 f = (p - Tocco.xy) / 46; float dent = Colore.w * exp(-dot(f, f)) * step(abs(p.x - Sotto.x), Sotto.y + 4) * step(abs(p.y - Sotto.z), Sotto.w + 4);
    a = melt(a, box(p - GocciaA.xy, GocciaA.zw, Raggi.x) + dent, Luce.z);
    a = melt(a, box(p - GocciaC.xy, GocciaC.zw, Raggi.z) + dent, Luce.z);
    return melt(a, box(p - GocciaB.xy, GocciaB.zw, Raggi.y) + dent, Luce.z);
}
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 p = uv * Area.xy - float2(Area.x * .5, 0);
    float d = scene(p);
    float2 n = float2(scene(p + float2(.5, 0)) - scene(p - float2(.5, 0)), scene(p + float2(0, .5)) - scene(p - float2(0, .5)));
    n /= max(length(n), 1e-3);
    float deep = max(-d, 0);
    // I raccordi con il bordo dello schermo
    float m = (abs(p.x - Posto.x) - Forma.x) / Forma.w, v = (p.y - Posto.z) / Forma.w;
    float flare = (sqrt(saturate(m)) + sqrt(saturate(v)) - 1) * Forma.w * .7;
    d = lerp(d, min(d, flare), step(0, m) * step(m, 1) * step(v, 1));
    float inside = saturate(.5 - d / Area.z);

    // Da nero a vetro; le gocce staccate sono tutte di vetro
    float low = saturate(max((p.y - Forma.y) / 8, Volo.z * (abs(p.x - Posto.x) - Forma.x) / 14));
    float g = lerp(Luce.x * smoothstep(Luce.y, Forma.y - 6, p.y), Luce.w, low);
    float band = lerp(32, lerp(18, 25, Colore.x), low), free = low * Colore.x; // le gocce libere sono piu' spesse: il bordo piega di piu'

    // Il bordo e' una lente: vicino al limite si vede, compresso, cio' che sta piu' all'interno
    float x = saturate(1 - deep / band), bend = 1 - sqrt(1 - x * x * .62); // mai cosi' ripida da ripiegare l'immagine: farebbe righe a pettine
    float2 off = n * bend * band * .9, toUv = 1 / Area.xy;
    float2 at = uv - off * toUv;
    at = at * Lastra.xy + Lastra.zw; off *= Lastra.xy;
    float3 fog = tex2D(Nebbia, at).rgb, sharp;
    sharp.r = tex2D(Vivo, at - off * toUv * .05).r; sharp.g = tex2D(Vivo, at).g; sharp.b = tex2D(Vivo, at + off * toUv * .07).b;
    float3 c = lerp(fog, sharp, saturate(x * .55 + .28 * g * g * (1 - Posto.w)) * (1 - .35 * low));
    float l = dot(c, float3(.2126, .7152, .0722)), lf = dot(fog, float3(.2126, .7152, .0722));
    c = max(lerp(l, c, 1.4), 0) * 1.2 / (1 + 2.3 * lf); // su una pagina bianca si scurisce da solo: il testo resta leggibile
    c *= 1 + .22 * free * (1 - x);
    c *= g * lerp(1, (1 - .22 * lf) * (1 - Posto.y), low);

    // Dove ci si appoggia il vetro si schiarisce e lascia passare il colore che ha davvero dietro: nessuna tinta inventata
    float2 to_ = (p - Tocco.xy) / Tocco.w;
    float lamp = low * saturate(Sotto.y + 3 - abs(p.x - Sotto.x)) * saturate(Sotto.w + 3 - abs(p.y - Sotto.z)) * Tocco.z * exp(-dot(to_, to_));
    float3 own = max(lerp(lf, fog, 1.25), 0) / (.30 + lf) * .85 + .10;

    // Il pulsante scelto e' verde scuro, gli altri appena piu' chiari
    float3 near_ = saturate(float3(GocciaA.z, GocciaB.z, GocciaC.z) + 3 - abs(p.x - float3(GocciaA.x, GocciaB.x, GocciaC.x)));
    near_ *= saturate(float3(GocciaA.w, GocciaB.w, GocciaC.w) + 3 - abs(p.y - float3(GocciaA.y, GocciaB.y, GocciaC.y)));
    float pick = dot(near_, Tinta.xyz);
    c = lerp(c + low * Tinta.w * .07 * (1 - pick), float3(.051, .184, .157), low * Tinta.w * .72 * pick * (1 - lamp));
    c += lamp * own;

    // Riflesso: un filo di luce, piu' forte dove il bordo guarda la luce
    float face = dot(n, float2(-.50, -.866));
    float line_ = smoothstep(1.7, .3, abs(deep - .7)) * (.16 + .55 * face * face * face * face + .12 * saturate(-face));
    c += g * (line_ + .05 * x * x);
    // Spessore: la luce entra dall'alto, attraversa e si raccoglie sul bordo opposto
    c += free * (x * x * (.05 + .17 * saturate(n.y) + .07 * saturate(-n.y)) * (.45 + lf) + .05 * smoothstep(.2, 1, saturate(-n.y)) * x);
    c += (frac(sin(dot(uv, float2(12.9898, 78.233)) * 437.5) * 437.58) - .5) / 255; // niente gradini nel buio

    float s = saturate(1 - scene(p - float2(0, 7)) / 34);
    float shade = s * s * .2 * Area.w * lerp(1, saturate((p.x - Posto.x - Forma.x) / 14), Volo.z); // l'ombra della notch non e' affar suo
    return float4(saturate(c) * inside, inside + (1 - inside) * shade);
}
