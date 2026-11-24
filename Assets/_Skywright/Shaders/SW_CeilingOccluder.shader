// 带洞的天花板遮挡体：洞外只写深度（冲上天花板的塔在洞外看不见），洞里什么都不做。
Shader "Skywright/CeilingOccluder"
{
    Properties { _Radius ("Radius (m)", Float) = 0.45  _Open ("Open", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-20" "RenderPipeline"="UniversalPipeline" }
        ZWrite On ColorMask 0 Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SW_SkyCommon.hlsl"
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 lp : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            CBUFFER_START(UnityPerMaterial) float _Radius, _Open; CBUFFER_END
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); o.lp = i.pos.xyz; return o; }
            half4 frag(V i) : SV_Target { if (_Open > 0.001) clip(SW_HoleK(i.lp.xz, _Radius, _Open) - 1); return 0; }
            ENDHLSL
        }
    }
}
