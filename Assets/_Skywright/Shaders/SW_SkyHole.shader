// 破顶洞口里的天空：按视线方向查全景天空（透视正确，像真的开了个窗）。深度放在最远处：
// 从洞里冲上去的塔会正常挡在天空前面；洞外由“带洞天花板遮挡体”只写深度，什么都看不见（透视看到真实天花板）。
Shader "Skywright/SkyHole"
{
    Properties
    {
        _Sky ("Sky", Cube) = "" {}
        _Exposure ("Exposure", Float) = 1
        _Flatten ("Flatten elevation", Range(0.2,1)) = 0.45
        _Radius ("Radius (m)", Float) = 0.45
        _Open ("Open", Range(0,1)) = 0
        [HDR] _EdgeColor ("Edge glow", Color) = (3,2,0.9,1)
        _Spin ("Spin (rad)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+450" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest LEqual Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SW_SkyCommon.hlsl"
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 lp : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            TEXTURECUBE(_Sky); SAMPLER(sampler_Sky);
            CBUFFER_START(UnityPerMaterial) float _Exposure, _Flatten, _Radius, _Open, _Spin; float4 _EdgeColor; CBUFFER_END
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.wp = TransformObjectToWorld(i.pos.xyz); o.lp = i.pos.xyz;
                o.pos = TransformWorldToHClip(o.wp);
                #if UNITY_REVERSED_Z
                o.pos.z = o.pos.w * 1e-6;          // 放到最远处
                #else
                o.pos.z = o.pos.w * (1 - 1e-6);
                #endif
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float k = SW_HoleK(i.lp.xz, _Radius, _Open);
                clip(1 - k);
                float3 d = normalize(i.wp - GetCameraPositionWS());
                d.y *= _Flatten; d = normalize(d);
                float c = cos(_Spin), s = sin(_Spin); d.xz = float2(c * d.x - s * d.z, s * d.x + c * d.z);
                half3 col = SAMPLE_TEXTURECUBE(_Sky, sampler_Sky, d).rgb * _Exposure;
                col = lerp(col, col * 0.55, smoothstep(0.75, 1.0, k) * 0.6);          // 洞壁附近略暗：有厚度感
                col += _EdgeColor.rgb * smoothstep(0.9, 1.0, k) * 0.8;               // 断口金边
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
