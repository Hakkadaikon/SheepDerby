// 道に貼る区画。ぬかるみ・クローバー・白線。頂点の濃さで縁をぼかす。_Arrow>0 なら、進む向きへ流れる矢印を光らせる
Shader "SheepDerby/Patch"
{
    Properties { _BaseMap ("Texture", 2D) = "white" {} _BaseColor ("Color", Color) = (1,1,1,1) _Gloss ("Gloss", Range(0,1)) = 0 _Arrow ("Arrow", Range(0,1)) = 0 _Tiling ("Tiling", Vector) = (1,1,0,0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Tiling;
            half4 _BaseColor;
            half _Gloss, _Arrow;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; half4 color : COLOR; half fog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * _Tiling.xy) * _BaseColor;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 n = normalize(i.normal), view = GetWorldSpaceNormalizeViewDir(i.world);
                half3 light = sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation + SampleSH(n);
                half3 c = s.rgb * light;
                if (_Gloss > 0)
                {
                    // 水たまりの照り返し
                    float3 wet = normalize(n + float3(s.g - 0.3, 0, s.r - 0.3) * 0.25);
                    half shine = pow(saturate(dot(reflect(-view, wet), sun.direction)), 60) * 2.2 + pow(1 - saturate(dot(wet, view)), 4) * 0.7;
                    c = lerp(c, SampleSH(float3(0, 1, 0)) * 0.9, saturate(shine * 0.55) * _Gloss) + sun.color * shine * 0.25 * _Gloss * sun.shadowAttenuation;
                }
                half a = s.a * i.color.a;
                if (_Arrow > 0)
                {
                    float x = abs(i.uv.x - 0.5) * 2, y = frac((i.uv.y - _Time.y * 0.9) * 3 + x * 0.62);
                    half mark = smoothstep(0.52, 0.58, y) * smoothstep(0.90, 0.84, y) * smoothstep(0.80, 0.72, x);
                    c = lerp(c, half3(1.5, 1.35, 0.35), mark * _Arrow);
                    a = max(a, mark * _Arrow);
                }
                return half4(MixFog(c, i.fog), a);
            }
            ENDHLSL
        }
    }
}
