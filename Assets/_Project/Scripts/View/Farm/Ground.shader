// 地面。uv0=道に沿った位置(m) uv1=場所(m) color.r=道らしさ color.g=わだち color.b=ぬれ
Shader "SheepDerby/Ground"
{
    Properties { _Dirt ("Dirt", 2D) = "gray" {} _Grass ("Grass", 2D) = "gray" {} _DirtTint ("Dirt tint", Color) = (1,1,1,1) _GrassTint ("Grass tint", Color) = (1,1,1,1) _GrassSize ("Grass size (m)", Float) = 5 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt); TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
        CBUFFER_START(UnityPerMaterial)
        float4 _Dirt_ST, _Grass_ST;
        half4 _DirtTint, _GrassTint;
        float _GrassSize;
        CBUFFER_END
        struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 place : TEXCOORD1; half4 color : COLOR; };
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float4 uv : TEXCOORD2; half4 color : COLOR; half fog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.uv = float4(v.uv, v.place);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 g = i.uv.zw / _GrassSize;
                // 大きさの違う2枚を混ぜて、繰り返しを目立たなくする
                half3 near = SAMPLE_TEXTURE2D(_Grass, sampler_Grass, g).rgb;
                half3 wide = SAMPLE_TEXTURE2D(_Grass, sampler_Grass, g.yx * 0.217 + 0.37).rgb;
                half patches = SAMPLE_TEXTURE2D(_Grass, sampler_Grass, g * 0.031).g;
                half3 grass = lerp(near, wide, 0.45) * _GrassTint.rgb * (0.72 + patches * 0.75);
                half3 dirt = lerp(SAMPLE_TEXTURE2D(_Dirt, sampler_Dirt, i.uv.xy / 3.2).rgb, SAMPLE_TEXTURE2D(_Dirt, sampler_Dirt, i.uv.xy / 11.7 + 0.31).rgb, 0.4) * _DirtTint.rgb;
                dirt *= 1 - i.color.g * 0.16;
                // 境目は、草の濃い所から先に草になる
                half road = smoothstep(0.32, 0.62, i.color.r + (0.5 - near.g) * 0.75 * (1 - abs(i.color.r * 2 - 1)) + (0.45 - wide.g) * 0.5 * (1 - abs(i.color.r * 2 - 1)));
                half3 albedo = lerp(grass, dirt, road);
                albedo *= 1 - i.color.b * 0.5;
                float3 n = normalize(i.normal);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 c = albedo * (sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation + SampleSH(n));
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normal : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS); o.normal = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normal), 0); }
            ENDHLSL
        }
    }
}
