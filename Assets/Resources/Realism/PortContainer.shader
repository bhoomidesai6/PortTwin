Shader "Port/Container" {
Properties { _Color("Paint", Color) = (1,1,1,1) _Pitch("Rib spacing", Float) = 0.16 _EmissionColor("Emission", Color) = (0,0,0,0) }
SubShader { Tags { "RenderType"="Opaque" }
CGPROGRAM
#pragma surface surf Standard fullforwardshadows addshadow
#pragma target 3.0
struct Input { float3 worldPos; float3 worldNormal; INTERNAL_DATA };
fixed4 _Color, _EmissionColor; float _Pitch;
float hash(float2 p) { return frac(sin(dot(p, float2(12.9898,78.233))) * 43758.5453); }
float noise(float2 p) {
    float2 i = floor(p), f = frac(p); f = f*f*(3-2*f);
    return lerp(lerp(hash(i), hash(i+float2(1,0)), f.x), lerp(hash(i+float2(0,1)), hash(i+1), f.x), f.y);
}
void surf(Input IN, inout SurfaceOutputStandard o) {
    o.Normal = float3(0,0,1);
    float3 n = WorldNormalVector(IN, float3(0,0,1));
    float3 t = WorldNormalVector(IN, float3(1,0,0)), b = WorldNormalVector(IN, float3(0,1,0));
    float3 p = IN.worldPos - float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 dir = abs(n.y) > 0.7 ? float3(1,0,0) : normalize(cross(float3(0,1,0), n));
    float phase = dot(p, dir) * 6.2832 / _Pitch;
    float fade = saturate(1 - fwidth(phase) * 0.4);      // avoids shimmer far away
    float slope = clamp(cos(phase) * 2, -1, 1) * 0.7 * fade;
    float dirt = noise(p.xz*3 + p.y) * 0.5 + noise(float2(dot(p,dir)*14, p.y*1.5)) * 0.5;
    float rust = smoothstep(0.68, 0.85, noise(p.xy*5 + p.z*7));
    float3 paint = _Color.rgb * (0.8 + 0.3*dirt) * (1 + 0.08*sin(phase)*fade);
    o.Albedo = lerp(paint, float3(0.22,0.09,0.04), rust*0.45);
    o.Normal = normalize(float3(dot(dir,t)*slope, dot(dir,b)*slope, 1));
    o.Metallic = 0.25; o.Smoothness = 0.42 - rust*0.3;
    o.Emission = _EmissionColor.rgb;
}
ENDCG }
Fallback "Standard" }
