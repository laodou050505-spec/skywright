// 天花板上的裂纹贴花（预乘透明，画在真实天花板的透视画面上）：
// _Warn 0→1：稳住时一圈金光 + 裂纹从中心往外长；_Open > 0：洞口外一圈放射裂纹，缝里透金光，慢慢冷却变暗。
Shader "Skywright/Crack"
{
    Properties
    {
        _Radius ("Radius (m)", Float) = 0.45
        _Open ("Open", Range(0,1)) = 0
        _Warn ("Warn", Range(0,1)) = 0
        _Heat ("Heat", Range(0,1)) = 1
        [HDR] _Glow ("Glow", Color) = (3,2,0.8,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Blend One OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SW_SkyCommon.hlsl"
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 lp : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            CBUFFER_START(UnityPerMaterial) float _Radius, _Open, _Warn, _Heat; float4 _Glow; CBUFFER_END
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); o.lp = i.pos.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.lp.xz; float r = length(p) / _Radius; float a = atan2(p.y, p.x);
                float grow = max(_Warn * 0.9, _Open > 0 ? 1.5 : 0);      // 裂纹长到多远（以洞半径为单位）
                float crack = 0;
                [unroll] for (int n = 0; n < 11; n++)
                {
                    float an = n * 0.5712 + SW_Hash(n) * 0.4;
                    float len = (0.7 + 0.8 * SW_Hash(n + 7.0)) * grow;
                    float wob = an + 0.05 * sin(r * 7.0 + n * 3.1) + 0.015 * sin(r * 19.0 + n);
                    float da = abs(atan2(sin(a - wob), cos(a - wob))) * r * _Radius;   // 到裂纹线的距离（米）
                    float w = 0.0022 * saturate(1.15 - r / max(len, 1e-3));
                    crack = max(crack, smoothstep(w, w * 0.3, da) * step(r, len));
                }
                float inHole = _Open > 0.001 ? step(SW_HoleK(p, _Radius, _Open), 1.0) : 0;
                crack *= 1 - inHole;
                float ring = _Warn * (1 - step(0.001, _Open)) * smoothstep(0.06, 0.0, abs(r - 0.85)) * (0.6 + 0.4 * sin(_Time.y * 6));
                float soot = _Open > 0.001 ? (1 - inHole) * smoothstep(1.3, 1.0, SW_HoleK(p, _Radius, _Open)) * 0.25 : 0;
                half3 glow = _Glow.rgb * (crack * (0.35 + 0.65 * _Heat) + ring);
                half alpha = saturate(crack * 0.85 + soot + ring * 0.3);
                half3 col = glow + half3(0.18, 0.15, 0.12) * soot * 0.3;
                return half4(col * 1, alpha);
            }
            ENDHLSL
        }
    }
}
