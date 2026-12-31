// タイムアタックで一緒に走る、過去の自分。輪郭だけがぼんやり光る
Shader "SheepDerby/Ghost"
{
    Properties { _Color ("Color", Color) = (0.55, 0.85, 1, 0.5) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half rim = pow(1 - abs(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world))), 1.6);
                half close = saturate((distance(i.world, _WorldSpaceCameraPos) - 3) / 4); // 目の前では消して、道を隠さない
                return half4(_Color.rgb * (0.7 + rim), (0.16 + rim * 0.7) * _Color.a * close);
            }
            ENDHLSL
        }
    }
}
