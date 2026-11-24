// 柔光特效（云团、火焰、光雾、金色微粒）：预乘透明混合，透视（MR）下 alpha 也正确。
// _Add：0 = 正常遮挡（云），1 = 纯加亮（火、光），中间值两者兼有。
Shader "Skywright/Glow"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _Add ("Additive", Range(0,1)) = 0
        _Fade ("Soft near (m)", Float) = 0.0
        _Facing ("Facing falloff", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float3 vpos : TEXCOORD1; float3 nws : TEXCOORD2; float3 wp : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; float4 _Color; float _Add; float _Fade; float _Facing; CBUFFER_END
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.pos = p.positionCS; o.vpos = p.positionVS; o.wp = p.positionWS; o.nws = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _MainTex); o.col = i.col; return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _Color * i.col;
                if (_Fade > 0) t.a *= saturate((-i.vpos.z - 0.05) / _Fade);   // 贴脸时淡出
                if (_Facing > 0) t.a *= pow(abs(dot(normalize(i.nws), normalize(GetCameraPositionWS() - i.wp))), _Facing);   // 体积光：正对视线的地方厚、边缘薄
                half3 rgb = t.rgb * t.a;
                return half4(rgb, t.a * (1 - _Add));
            }
            ENDHLSL
        }
    }
}
