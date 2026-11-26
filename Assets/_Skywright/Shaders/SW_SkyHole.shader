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
        // 穹顶油画模式（封面用）：视线穿过洞口打到半径 _DomeR 的虚拟半球上，按等距方位投影取圆形油画（中心 = 天顶）
        _Dome ("Dome painting (circular)", 2D) = "black" {}
        _UseDome ("Use dome", Float) = 0
        _DomeR ("Dome radius (m)", Float) = 1.4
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
            TEXTURE2D(_Dome); SAMPLER(sampler_Dome);
            CBUFFER_START(UnityPerMaterial) float _Exposure, _Flatten, _Radius, _Open, _Spin, _UseDome, _DomeR; float4 _EdgeColor; CBUFFER_END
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
                float c = cos(_Spin), s = sin(_Spin);
                half3 col;
                if (_UseDome > 0.5)
                {
                    // 局部空间：洞口平面 y = 0、洞心在原点（物体不缩放）。从洞口这一点沿视线往上，和半球 |h| = R 求交
                    float3 p = i.lp; float3 dl = normalize(mul((float3x3)GetWorldToObjectMatrix(), d));
                    float b = dot(p, dl), cc = dot(p, p) - _DomeR * _DomeR;
                    float t = -b + sqrt(max(0, b * b - cc));
                    float3 n = (p + t * dl) / _DomeR;
                    float2 xz = float2(c * n.x - s * n.z, s * n.x + c * n.z);
                    float th = acos(saturate(n.y)) / (PI * 0.5);              // 0 = 天顶，1 = 穹顶脚
                    float2 uv = 0.5 + 0.5 * th * xz / max(1e-5, length(xz));
                    col = SAMPLE_TEXTURE2D(_Dome, sampler_Dome, uv).rgb * _Exposure;
                }
                else
                {
                    d.y *= _Flatten; d = normalize(d);
                    d.xz = float2(c * d.x - s * d.z, s * d.x + c * d.z);
                    col = SAMPLE_TEXTURECUBE(_Sky, sampler_Sky, d).rgb * _Exposure;
                }
                col = lerp(col, col * 0.55, smoothstep(0.75, 1.0, k) * 0.6);          // 洞壁附近略暗：有厚度感
                col += _EdgeColor.rgb * smoothstep(0.9, 1.0, k) * 0.8;               // 断口金边
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
