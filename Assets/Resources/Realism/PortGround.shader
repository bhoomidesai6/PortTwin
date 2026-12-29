Shader "Port/Ground" {
Properties { _Color("Tint", Color) = (1,1,1,1) _MainTex("Albedo", 2D) = "white" {} _BumpMap("Normal", 2D) = "bump" {} _Size("Metres per tile", Float) = 8 }
SubShader { Tags { "RenderType"="Opaque" }
CGPROGRAM
#pragma surface surf Standard fullforwardshadows
#pragma target 3.0
struct Input { float3 worldPos; float3 worldNormal; INTERNAL_DATA };
sampler2D _MainTex, _BumpMap; fixed4 _Color; float _Size;
void surf(Input IN, inout SurfaceOutputStandard o) {
    o.Normal = float3(0,0,1);
    float3 n = WorldNormalVector(IN, float3(0,0,1));
    float3 t = WorldNormalVector(IN, float3(1,0,0)), b = WorldNormalVector(IN, float3(0,1,0));
    bool flat_ = abs(n.y) > 0.5;
    float3 u = flat_ ? float3(1,0,0) : float3(1,0,1), v = flat_ ? float3(0,0,1) : float3(0,1,0);
    float2 uv = float2(dot(IN.worldPos,u), dot(IN.worldPos,v)) / _Size;
    float macro = tex2D(_MainTex, uv*0.09).g;               // large patches hide tiling
    float stain = tex2D(_MainTex, uv*0.031 + 0.4).r;
    o.Albedo = tex2D(_MainTex, uv).rgb * _Color.rgb * (0.65 + macro) * (0.75 + stain*0.7);
    float3 bump = UnpackNormal(tex2D(_BumpMap, uv));
    float3 d = u*bump.x + v*bump.y;
    o.Normal = normalize(float3(dot(d,t), dot(d,b), 1));
    o.Smoothness = 0.12;
}
ENDCG }
Fallback "Standard" }
