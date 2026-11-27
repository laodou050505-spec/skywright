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
        _Pre ("Pre-warn outline", Range(0,1)) = 0
        _Runes ("Runes (R core, G halo)", 2D) = "black" {}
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
            CBUFFER_START(UnityPerMaterial) float _Radius, _Open, _Warn, _Heat, _Pre; float4 _Glow; float4 _Runes_ST; CBUFFER_END
            TEXTURE2D(_Runes); SAMPLER(sampler_Runes);
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); o.lp = i.pos.xyz; return o; }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.lp.xz; float r = length(p) / _Radius; float a = atan2(p.y, p.x);
                float grow = max(saturate((_Warn - 0.7) / 0.3) * 0.75, _Open > 0 ? 1.5 : 0);   // 裂纹：铭文环快画满时才从中心长出
                // 11-27 用户：裂缝要更自然（原来是 11 条正弦弯曲、粗细均匀的放射线，像金丝）→
                //   折线噪声走向（三个频率叠加、分段拐折）+ 每条两根支裂 + 越往外越细且粗细随机；缝里是深色裂隙，热的时候才透金光
                float crack = 0;
                [unroll] for (int n = 0; n < 9; n++)
                {
                    float an = n * 0.698 + SW_Hash(n) * 0.5;
                    float len = (0.65 + 0.85 * SW_Hash(n + 7.0)) * grow;
                    float wob = an + 0.11 * SW_VN(r * 5.0 + n * 3.7) + 0.045 * SW_VN(r * 14.0 + n * 9.1) + 0.018 * SW_VN(r * 37.0 + n * 1.3);
                    float da = abs(atan2(sin(a - wob), cos(a - wob))) * r * _Radius;   // 到裂纹线的距离（米）
                    float taper = pow(saturate(1.0 - r / max(len, 1e-3)), 0.7);
                    float w = 0.0026 * taper * (0.55 + 0.9 * SW_Hash(floor(r * 9.0) + n * 13.0));
                    crack = max(crack, smoothstep(w, w * 0.25, da) * step(r, len));
                    // 两根支裂：从主裂纹中段分出，往一侧斜着走一小段
                    [unroll] for (int b = 0; b < 2; b++)
                    {
                        float r0 = len * (0.3 + 0.35 * SW_Hash(n * 5.0 + b + 2.0));
                        float side = SW_Hash(n * 3.0 + b) > 0.5 ? 1.0 : -1.0;
                        float bl = len * (0.18 + 0.2 * SW_Hash(n * 7.0 + b));
                        float t = (r - r0) / max(bl, 1e-3);
                        float bw = an + 0.11 * SW_VN(r0 * 5.0 + n * 3.7) + side * (0.22 + 0.15 * SW_Hash(n + b * 11.0)) * saturate(t) + 0.03 * SW_VN(r * 21.0 + n + b * 5.0);
                        float db = abs(atan2(sin(a - bw), cos(a - bw))) * r * _Radius;
                        float wb = 0.0016 * saturate(1.0 - t);
                        crack = max(crack, smoothstep(wb, wb * 0.25, db) * step(0.0, t) * step(t, 1.0));
                    }
                }
                float inHole = _Open > 0.001 ? step(SW_HoleK(p, _Radius, _Open), 1.0) : 0;
                crack *= 1 - inHole;
                // 铭文环（预告 + 倒计时）：两道细线夹一圈希腊刻铭，稳住期间沿圆周一点点“画”出来，画满 = 破顶。
                // 塔接近天花板时（_Pre）先浮出淡淡的整圈轮廓；不闪烁，只有很慢的呼吸。
                float notOpen = 1 - step(0.001, _Open);
                float a01 = frac(atan2(p.x, -p.y) / 6.2832 + 1.0);                       // 从玩家对面那一点起顺时针一圈 0→1
                float drawn = smoothstep(a01 - 0.01, a01 + 0.01, _Warn * 1.02);
                float lines = smoothstep(0.012, 0.0, abs(r - 0.80)) + smoothstep(0.012, 0.0, abs(r - 0.96));
                float band = step(0.82, r) * step(r, 0.94);
                float2 ruv = float2(a01 * 5.0, (r - 0.82) / 0.12);
                half4 rt = SAMPLE_TEXTURE2D(_Runes, sampler_Runes, ruv);
                float glyph = band * (rt.r + rt.g * 0.35);
                float breathe = 0.85 + 0.15 * sin(_Time.y * 1.6);
                float ring = notOpen * (lines + glyph) * (_Pre * 0.6 + drawn * _Warn * 0.9 + drawn * 0.25 * step(0.001, _Warn)) * breathe;
                float soot = _Open > 0.001 ? (1 - inHole) * smoothstep(1.3, 1.0, SW_HoleK(p, _Radius, _Open)) * 0.25 : 0;
                half3 glow = _Glow.rgb * (crack * 0.9 * _Heat * _Heat + ring);   // 金光只在热的时候（刚裂开）透出来，冷了就是普通裂缝
                half alpha = saturate(crack * 0.8 + soot + ring * 0.45);
                half3 col = glow + half3(0.10, 0.085, 0.07) * crack * 0.25 + half3(0.18, 0.15, 0.12) * soot * 0.3;   // 冷却后：深色裂隙（预乘透明下颜色接近 0 = 暗缝）
                return half4(col * 1, alpha);
            }
            ENDHLSL
        }
    }
}
