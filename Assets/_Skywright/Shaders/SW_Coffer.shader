// 虚拟天顶（藻井圆盘）专用（11-28）：简单光照的大理石 / 金，外加两个“洞口”把圆盘挖开。
//   为什么不用 URP Lit：洞里的天空面把深度放在最远处（让冲上去的塔挡在天空前面），圆盘会把天空整个盖住 → 圆盘自己要在洞口里裁掉。
//   洞口形状和天空面、灰泥断面完全一致（SW_SkyCommon 的 SW_HoleK）。两个洞由 C# 每帧写全局参数：
//     _SW_Hole0 / _SW_Hole0Open = 破顶的洞（SkyBreak），_SW_Hole1 / _SW_Hole1Open = 封面破洞（CoverStage）。xyz = 洞心（世界），w = 半径。
//   不带任何关键字（打包不会被剔除变体）；排在天花板遮挡平面（Geometry-20）之前画。
Shader "Skywright/Coffer"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Color", Color) = (0.95, 0.92, 0.86, 1)
        _Gold ("Gold (0/1)", Float) = 0
        _BumpScale ("Bump", Float) = 0.6
        _Lift ("Lift (min brightness)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-30" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SW_SkyCommon.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; float2 uv : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; float4 _BaseColor; float _Gold; float _BumpScale; float _Lift; CBUFFER_END
            float4 _SW_Hole0, _SW_Hole1; float _SW_Hole0Open, _SW_Hole1Open;
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.wp = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(i.n); o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }
            half4 frag(V i) : SV_Target
            {
                // 洞里不画（SW_HoleK < 1 = 在洞里）；张开度 0 时整块都在
                if (_SW_Hole0Open > 0.001 && SW_HoleK(i.wp.xz - _SW_Hole0.xz, _SW_Hole0.w, _SW_Hole0Open) < 1.0) discard;
                if (_SW_Hole1Open > 0.001 && SW_HoleK(i.wp.xz - _SW_Hole1.xz, _SW_Hole1.w, _SW_Hole1Open) < 1.0) discard;
                float3 n = normalize(i.n);
                float3 tg = normalize(i.t.xyz); float3 bt = cross(n, tg) * i.t.w;
                float3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                n = normalize(tg * tn.x + bt * tn.y + n * tn.z);
                half3 alb = _Gold > 0.5 ? _BaseColor.rgb : SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                Light L = GetMainLight();
                half3 amb = SampleSH(n);
                half ndl = saturate(dot(n, L.direction));
                half3 col = alb * (amb * 1.15 + L.color * ndl * 0.85 + _Lift);
                if (_Gold > 0.5)
                {
                    // 金：环境光按“金色金属”反射 + 主光高光（天顶在头顶、主光多半照不到底面，主要靠环境光亮起来）
                    float3 v = normalize(GetCameraPositionWS() - i.wp); float3 h = normalize(L.direction + v);
                    half spec = pow(saturate(dot(n, h)), 48.0) * 1.4;
                    col = alb * (amb * 1.6 + L.color * (ndl * 0.6 + spec)) + alb * 0.12;
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
