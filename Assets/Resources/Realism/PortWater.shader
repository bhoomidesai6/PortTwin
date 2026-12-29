Shader "Port/Water" {
Properties { _Color("Deep colour", Color) = (0.025,0.075,0.11,1) _Wave("Wave strength", Range(0,1)) = 0.22 }
SubShader { Tags { "RenderType"="Opaque" }
CGPROGRAM
#pragma surface surf Standard
#pragma target 3.0
struct Input { float3 worldPos; float3 worldNormal; INTERNAL_DATA };
fixed4 _Color; float _Wave;
void surf(Input IN, inout SurfaceOutputStandard o) {
    o.Normal = float3(0,0,1);
    float3 t = WorldNormalVector(IN, float3(1,0,0)), b = WorldNormalVector(IN, float3(0,1,0));
    float2 p = IN.worldPos.xz, slope = 0;
    float k = 0.55, a = 1, angle = 0.3;
    for (int i = 0; i < 7; i++) {
        float2 d = float2(cos(angle), sin(angle));
        float warp = sin(dot(p, d.yx)*k*0.37 + i) * 1.8;     // bends the wave crests
        float phase = dot(p,d)*k + _Time.y*sqrt(9.8*k)*0.6 + warp;
        slope += d * cos(phase) * a * saturate(1 - fwidth(phase)*0.35);
        k *= 1.55; a *= 0.78; angle += 2.4;
    }
    float3 w = float3(slope.x, 0, slope.y) * _Wave;
    o.Normal = normalize(float3(dot(w,t), dot(w,b), 1));
    o.Albedo = _Color.rgb;
    o.Metallic = 0.1; o.Smoothness = 0.82;
}
ENDCG }
Fallback "Standard" }
