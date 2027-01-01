// Snow over everything that looks at the sky.
//
// A full screen pass the client runs between the game's geometry and its lights
// (see Winter/SnowCover.cs). It knows, for every pixel, where in the world it is, which way
// the surface faces and how high the roof of the world is above that very spot, and
// lays snow where the surface is open to the sky. The sun and the shadows then fall
// on that snow as they fall on anything else.
//
// Built by tools/shader (build.py), which packs it into snow.bundle.

Texture2D    _CameraDepthTexture : register(t0);  SamplerState sampler_CameraDepthTexture : register(s0);
Texture2D    _SnowNormals        : register(t1);  SamplerState sampler_SnowNormals        : register(s1);
Texture2D    _SnowTop            : register(t2);  SamplerState sampler_SnowTop            : register(s2);
Texture2D    _SnowNoise          : register(t3);  SamplerState sampler_SnowNoise          : register(s3);

float4 _SnowRay0;      // clip position -> direction from the camera, three rows and w
float4 _SnowRay1;
float4 _SnowRay2;
float4 _SnowRay3;
float4 _SnowEye;       // the camera's place; w: how much snow there is, 0..1
float4 _SnowMap;       // x: 1 / metres the height map covers, y: 1 / its pixels, z: the lowest height in it, w: how many metres it is tall
float4 _SnowRange;     // x: where the height map begins to fade, y: 1 / metres of the fading, z: its pixels
float4 _SnowColor;     // colour of the snow
float4 _SnowShade;     // colour of the hollows in it
float4 _SnowAmbient;   // light from the sky

struct V { float4 pos : SV_Position; float2 clip : TEXCOORD0; };

V vert(float4 p : POSITION0, float2 uv : TEXCOORD0)
{
    V o;
    o.pos = float4(p.xy, 0.5, 1);
    o.clip = p.xy;
    return o;
}

struct G { float4 albedo : SV_Target0; float4 specular : SV_Target1; float4 normal : SV_Target2; float4 light : SV_Target3; };

G frag(V i)
{
    float2 uv = float2(i.clip.x * 0.5 + 0.5, 0.5 - i.clip.y * 0.5);
    float depth = _CameraDepthTexture.SampleLevel(sampler_CameraDepthTexture, uv, 0).r;
    clip(depth - 1e-7);                                     // the sky

    float4 at = float4(i.clip, depth, 1);
    float3 ray = float3(dot(_SnowRay0, at), dot(_SnowRay1, at), dot(_SnowRay2, at)) / dot(_SnowRay3, at);
    float3 p = ray + _SnowEye.xyz;
    float far = length(ray);

    float3 n = normalize(_SnowNormals.SampleLevel(sampler_SnowNormals, uv, 0).xyz * 2 - 1);

    // how open to the sky this spot is
    float2 m = p.xz * _SnowMap.x * _SnowRange.z - 0.5;      // in pixels of the map
    float2 cell = floor(m), f = m - cell;
    float open = 0, sum = 0, high = -1e5, low = 1e5, known = 1;
    [unroll] for (int y = -1; y <= 2; y++)
    [unroll] for (int x = -1; x <= 2; x++)
    {
        float d = _SnowTop.SampleLevel(sampler_SnowTop, (cell + float2(x, y) + 0.5) * _SnowMap.y, 0).r;
        float top = _SnowMap.z + d * _SnowMap.w;
        float2 a = saturate(1 - abs(float2(x, y) - f) * 0.5);
        float w = a.x * a.y;
        open += w * (1 - smoothstep(0.25, 0.45, top - p.y - far * 0.004));
        sum += w;
        if (x >= 0 && y >= 0 && x <= 1 && y <= 1) { high = max(high, top); low = min(low, top); }
        if (d <= 0) known = 0;
    }
    open /= sum;
    // what stands out above the map's own roof is a player, a car or a thing on the ground
    float loose = smoothstep(0, 0.02 + far * 0.001, p.y - high - (0.03 + far * 0.004 + (high - low)));
    open = lerp(1, open * (1 - loose), known);
    float2 away = abs(p.xz - _SnowEye.xz);
    open = lerp(open, 1, saturate((max(away.x, away.y) - _SnowRange.x) * _SnowRange.y));

    // each size of cloud is turned its own way, or the tiling would show from the air
    float4 wide = _SnowNoise.Sample(sampler_SnowNoise, float2(p.x * 0.6 - p.z * 0.8, p.x * 0.8 + p.z * 0.6) * 0.0061);
    float4 big = _SnowNoise.Sample(sampler_SnowNoise, p.xz * 0.043);
    big = lerp(big, float4(0.5, 0.5, 0.5, 0.5), saturate((far - 60) / 320));
    float4 mid = _SnowNoise.Sample(sampler_SnowNoise, p.xz * 0.21 + big.xy * 0.1);
    float4 fine = _SnowNoise.Sample(sampler_SnowNoise, p.xz * 1.3);
    float ragged = (mid.x - 0.5) * 0.7 + (fine.x - 0.5) * 0.35;

    float thick = smoothstep(0.45, 0.66, n.y + ragged * 0.35);
    float dust = smoothstep(-0.05, 0.80, n.y + ragged * 0.6) * 0.34;
    float snow = max(thick, dust) * open * _SnowEye.w;
    clip(snow - 0.004);

    // soft drifts: the snow is rounder than what lies under it
    float soft = saturate(1 - far / 90);
    float3 bump = float3(big.z - 0.5, 0, big.w - 0.5) * 0.34 + float3(mid.z - 0.5, 0, mid.w - 0.5) * 0.30 * soft
                + float3(fine.z - 0.5, 0, fine.w - 0.5) * 0.22 * saturate(1 - far / 25);
    float3 s = normalize(lerp(n, float3(0, 1, 0), 0.45) + bump);

    float hollow = saturate(0.55 + (wide.x - 0.5) * 0.7 + (big.x - 0.5) * 0.8 + (mid.x - 0.5) * 0.7 + (fine.x - 0.5) * 0.35 * soft);
    float3 color = lerp(_SnowShade.rgb, _SnowColor.rgb, hollow);

    // sparkles near the eye
    float glint = _SnowNoise.Sample(sampler_SnowNoise, p.xz * 7.3).y * _SnowNoise.Sample(sampler_SnowNoise, p.zx * 5.1 + 0.37).y;
    glint = smoothstep(0.62, 0.74, glint) * saturate(1 - far / 30) * thick;

    G o;
    o.albedo = float4(color, snow);
    o.specular = float4((0.03 + glint * 0.55).xxx, snow);
    o.normal = float4(s * 0.5 + 0.5, snow);
    o.light = float4(color * _SnowAmbient.rgb * (0.9 + 0.1 * s.y), snow);
    return o;
}
