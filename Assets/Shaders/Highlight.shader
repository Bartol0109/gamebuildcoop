// Laid over whatever the player can use: a soft glow that is strongest along the silhouette.
Shader "Restaurant/Highlight"
{
    Properties { _Color ("Color", Color) = (1, .85, .35, .5) _Fill ("Fill", Range(0, 1)) = .25 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Fill;
            CBUFFER_END
            struct In { float4 position : POSITION; float3 normal : NORMAL; };
            struct V { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; };
            V Vert(In i)
            {
                V o;
                float3 world = TransformObjectToWorld(i.position.xyz);
                o.position = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.view = GetWorldSpaceViewDir(world);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half rim = 1 - saturate(abs(dot(normalize(i.normal), normalize(i.view))));
                return half4(_Color.rgb, _Color.a * saturate(_Fill + rim * rim));
            }
            ENDHLSL
        }
    }
}
