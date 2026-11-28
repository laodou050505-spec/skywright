// 火盆里的炭块（11-27 重做火焰）：不透明、不带任何关键字（打包不会被剔除）。
//   底色是带一点主光明暗的焦黑炭；缝隙（顶点色 A：越靠下 / 越靠里越接近 1）和噪声斑块里透出橙红余火，
//   余火随时间缓慢呼吸流动（每块炭相位不同，靠世界坐标错开）；_Heat 控制整体火力（命没了 → 0，余火慢慢熄成灰黑）。
Shader "Skywright/Coals"
{
    Properties
    {
        [HDR] _Hot ("Hot", Color) = (2.6, 0.95, 0.22, 1)
        _Char ("Char", Color) = (0.075, 0.062, 0.055, 1)
        _Heat ("Heat", Range(0, 1)) = 1
        _Scale ("Noise Scale", Float) = 260
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 col : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            CBUFFER_START(UnityPerMaterial) float4 _Hot; float4 _Char; float _Heat; float _Scale; CBUFFER_END
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.wp = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.wp); o.n = TransformObjectToWorldNormal(i.n); o.col = i.col; return o;
            }
            float h3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float n3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(h3(i), h3(i + float3(1,0,0)), f.x), lerp(h3(i + float3(0,1,0)), h3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h3(i + float3(0,0,1)), h3(i + float3(1,0,1)), f.x), lerp(h3(i + float3(0,1,1)), h3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                Light L = GetMainLight();
                half lit = 0.35 + 0.65 * saturate(dot(n, L.direction));
                float3 p = i.wp * _Scale;
                float t = _Time.y;
                // 余火斑块：两层噪声，一层慢慢流动、一层呼吸
                float a = n3(p + float3(0, -t * 0.35, t * 0.12));
                float b = n3(p * 2.3 + float3(t * 0.2, 0, 0));
                float crack = saturate((a * 0.65 + b * 0.35 - 0.56) * 6.0); crack *= crack;
                float breathe = 0.72 + 0.28 * sin(t * 1.6 + n3(i.wp * 40) * 6.28);
                float inner = i.col.a;                                  // 缝隙 / 底部
                float glow = saturate(crack * (0.25 + 1.1 * inner) + inner * inner * inner * 0.55) * breathe * _Heat;
                half3 c = _Char.rgb * lit * (1 + 0.6 * _Heat * inner);
                c = lerp(c, _Hot.rgb * (0.55 + 0.45 * glow), saturate(glow * 1.15));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
