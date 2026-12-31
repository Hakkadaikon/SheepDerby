// 羊の毛。体の表面を層にして少しずつ浮かせ、縮れた模様で切り抜く。
// uv0.x=層の高さ(0〜1) uv0.y=その場所の毛の長さ(m) uv1=動く前の位置(m) uv2=動く前の法線。毛並みが体に貼り付いて動くよう、模様は uv1 で引く
Shader "SheepDerby/Wool"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,0)
        _Curl ("Curl", 2D) = "gray" {}
        _Length ("Length", Range(0,1)) = 1
        _Golden ("Golden", Range(0,1)) = 0
        _Sway ("Sway", Range(0,2)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Curl); SAMPLER(sampler_Curl);
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor, _EmissionColor;
        float4 _Curl_ST;
        float _Length, _Golden, _Sway;
        CBUFFER_END
        struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float3 rest : TEXCOORD1; float3 restNormal : TEXCOORD2; };

        float3 Lift(Attributes v)
        {
            float tall = v.uv.x * v.uv.y * _Length;
            // 毛先ほど、垂れて後ろへなびく
            float3 bend = float3(0, -0.10, -_Sway * 0.42) * v.uv.x * v.uv.x;
            return v.positionOS + (v.normalOS + bend) * tall;
        }
        // 毛の束の高さ。3方向から貼って混ぜる
        half2 Curls(float3 p, float3 n)
        {
            float3 w = pow(abs(n), 4); w /= w.x + w.y + w.z;
            p *= 3.4;
            return SAMPLE_TEXTURE2D(_Curl, sampler_Curl, p.zy).rg * w.x + SAMPLE_TEXTURE2D(_Curl, sampler_Curl, p.xz).rg * w.y + SAMPLE_TEXTURE2D(_Curl, sampler_Curl, p.xy).rg * w.z;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float3 rest : TEXCOORD2; float3 restNormal : TEXCOORD3; float2 uv : TEXCOORD4; half fog : TEXCOORD5; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(Lift(v));
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.rest = v.rest;
                o.restNormal = v.restNormal;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half2 curl = Curls(i.rest, i.restNormal);
                half layer = i.uv.x;
                // 短い所ほど薄く。根元の層はすき間なく塗る
                clip(curl.r - layer * 0.93 - 0.02 + step(layer, 0.001) - step(i.uv.y * _Length, 0.004) * layer * 4 - step(_Length, 0.03) * 4);
                float3 n = normalize(i.normal);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half facing = dot(n, sun.direction);
                // 毛は光を通すので、陰の側にも回り込む
                half lit = saturate(facing * 0.62 + 0.38) * lerp(0.35, 1, sun.shadowAttenuation);
                half tip = saturate(layer * 0.75 + curl.r * 0.45 - 0.12);
                half deep = lerp(0.26, 0.96, tip * tip * (3 - 2 * tip)); // 奥ほど暗い
                half3 color = _BaseColor.rgb * (0.80 + curl.g * 0.22);
                color = lerp(color, half3(1.0, 0.66, 0.12) * (0.7 + curl.g * 0.6), _Golden);
                half rim = pow(1 - saturate(dot(n, view)), 3);
                half3 c = color * deep * (sun.color * lit + SampleSH(n) * 1.05) + color * sun.color * rim * 0.16 * sun.shadowAttenuation;
                c += _EmissionColor.rgb * (0.4 + layer) + _Golden * color * (0.22 + rim * 1.4) * deep;
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            // 影は、真ん中より少し上の層だけで落とす
            float4 vert(Attributes v) : SV_POSITION
            {
                if (abs(v.uv.x - 0.6) > 0.045) return float4(0, 0, 0, 0) / 0.0001;
                float3 world = TransformObjectToWorld(Lift(v)), normal = TransformObjectToWorldNormal(v.normalOS);
                float4 p = TransformWorldToHClip(ApplyShadowBias(world, normal, _LightDirection));
                return ApplyShadowClamping(p);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 rest : TEXCOORD0; float3 restNormal : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(Lift(v));
                o.rest = v.rest; o.restNormal = v.restNormal; o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(Curls(i.rest, i.restNormal).r - i.uv.x * 0.93 - 0.02 + step(i.uv.x, 0.001));
                return i.positionCS.z;
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 rest : TEXCOORD0; float3 restNormal : TEXCOORD1; float2 uv : TEXCOORD2; float3 normal : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(Lift(v));
                o.rest = v.rest; o.restNormal = v.restNormal; o.uv = v.uv;
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(Curls(i.rest, i.restNormal).r - i.uv.x * 0.93 - 0.02 + step(i.uv.x, 0.001));
                return half4(normalize(i.normal), 0);
            }
            ENDHLSL
        }
    }
}
