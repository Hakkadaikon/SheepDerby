// 閃光・炎・煙・砂埃をまとめて描く。uv.z=熱（正:炎の色、負:光として足す、0:頂点色のまま）、uv.w=燃え尽きた割合
Shader "SheepDerby/EffectBlend"
{
    Properties { _BaseMap ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; float eye : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.color = half4(SRGBToLinear(v.color.rgb), v.color.a);
                o.uv = v.uv;
                o.eye = -TransformWorldToView(world).z;
                return o;
            }
            // 冷えた所から 暗い赤 → 橙 → 黄 → 白
            half3 Fire(half t)
            {
                half3 c = lerp(half3(0.10, 0.03, 0.015), half3(1.6, 0.30, 0.03), smoothstep(0.08, 0.38, t));
                c = lerp(c, half3(3.2, 1.55, 0.22), smoothstep(0.34, 0.66, t));
                return lerp(c, half3(5.0, 4.2, 2.7), smoothstep(0.66, 1.0, t));
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                half heat = i.uv.z, gone = i.uv.w;
                // 燃え尽きるほど、薄い所から穴があいてちぎれる
                half a = (gone > 0.001 ? smoothstep(gone, gone + 0.24, s.a) : s.a) * i.color.a;
                if (i.uv.x < 0.25 || i.uv.x > 0.5 || i.uv.y > 0.5) // 白一色のマス（輪・火花・軌跡）以外は、床や壁との境目をぼかす
                {
                    float scene = LinearEyeDepth(SampleSceneDepth(i.positionCS.xy / _ScaledScreenParams.xy), _ZBufferParams);
                    a *= saturate((scene - i.eye) / 0.3 + (heat < 0 ? 0.35 : 0));
                }
                if (heat > 0)
                {
                    half t = saturate((s.a - gone) * 0.95 + s.r * 0.35) * heat;
                    return half4(Fire(t) * i.color.rgb * a, a * (1 - 0.45 * saturate(t)));
                }
                if (heat < 0) return half4(i.color.rgb * (-heat * a), a * 0.25);
                return half4(i.color.rgb * s.r * a, a);
            }
            ENDHLSL
        }
    }
}
