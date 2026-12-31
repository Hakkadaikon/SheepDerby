// 写真から作った一周の空。u=方角、v=仰角（地平線の近くほど細かい）
Shader "SheepDerby/Sky"
{
    Properties { _MainTex ("Panorama", 2D) = "gray" {} _Zenith ("Zenith", Color) = (0.3,0.5,0.8,1) _Turn ("Turn", Float) = 0 _Exposure ("Exposure", Float) = 1 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Zenith;
            float _Turn, _Exposure;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(float4 v : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.xyz);
                o.dir = v.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = degrees(asin(clamp(d.y, -1, 1)));
                float u = atan2(d.x, d.z) / (2 * PI) + 0.5 + _Turn / 360;
                float v = sqrt(saturate((up + 6) / 66)); // FarmTextures の SkyLow, SkyHigh と同じ
                half3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, float2(u, v), 0).rgb;
                c = lerp(c, _Zenith.rgb, smoothstep(50, 60, up));
                return half4(c * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
