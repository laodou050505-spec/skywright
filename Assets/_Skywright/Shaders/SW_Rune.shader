// 井口刻铭：贴图 R = 字，G = 光晕。_Glow 控制亮度（平时微光，稳住 / 爆发时点亮），_Flow 让光沿字流动。
Shader "Skywright/Rune"
{
    Properties
    {
        _MainTex ("Runes (R core, G halo)", 2D) = "black" {}
        [HDR] _Color ("Core", Color) = (2.2,1.5,0.6,1)
        [HDR] _Halo ("Halo", Color) = (1.2,0.6,0.15,1)
        _Glow ("Glow", Range(0,3)) = 0.6
        _Flow ("Flow", Range(0,1)) = 0.3
        _Opacity ("Opacity", Range(0,1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Back
        Offset -1, -1
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; float4 _Color; float4 _Halo; float _Glow; float _Flow; float _Opacity; CBUFFER_END
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o; }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float wave = 0.75 + 0.25 * sin(i.uv.x * 6.2832 * 3 - _Time.y * 1.6) * _Flow;
                half3 rgb = (_Color.rgb * t.r + _Halo.rgb * t.g * 0.6) * _Glow * wave;
                half a = saturate(t.r * 0.9 + t.g * 0.2) * saturate(_Glow);
                return half4(rgb, a * _Opacity);   // 井口刻铭 0.6（光）；提示碑上的符文图示 1（像刻字一样实）
            }
            ENDHLSL
        }
    }
}
