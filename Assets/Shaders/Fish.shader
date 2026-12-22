// Skin and clothes of everybody who walks around. The colour of each part is a point on the palette (first coordinates); scales and cloth
// are laid on from three sides at the place each point has while standing still, so they stay put when the body bends.
Shader "Restaurant/Fish"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Palette", 2D) = "white" {}
        _Skin ("Skin", 2D) = "white" {}
        _Cloth ("Cloth", 2D) = "white" {}
        _SkinSize ("Skin, metres", Float) = .4
        _ClothSize ("Cloth, metres", Float) = .4
        _Brighter ("Makes up for the pictures", Float) = 1.1
        _Smoothness ("Wet", Range(0, 1)) = .3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        float4 _BaseMap_ST;
        float _SkinSize, _ClothSize, _Brighter, _Smoothness;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Skin); SAMPLER(sampler_Skin);
        TEXTURE2D(_Cloth); SAMPLER(sampler_Cloth);
        struct In
        {
            float4 position : POSITION; float3 normal : NORMAL; float2 colour : TEXCOORD0;
            float4 rest : TEXCOORD1;        // where it is while standing still; 1 = skin, 2 = cloth, 0 = neither
            float3 facing : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            struct V
            {
                float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half fog : TEXCOORD2;
                float2 colour : TEXCOORD3; float4 rest : TEXCOORD4; float3 facing : TEXCOORD5;
            };
            V Vert(In i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                o.world = TransformObjectToWorld(i.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.fog = ComputeFogFactor(o.position.z);
                o.colour = i.colour;
                o.rest = i.rest;
                o.facing = i.facing;
                return o;
            }
            half3 Around(TEXTURE2D_PARAM(t, s), float3 p, half3 w)
            {
                return SAMPLE_TEXTURE2D(t, s, p.zy).rgb * w.x + SAMPLE_TEXTURE2D(t, s, p.xz).rgb * w.y + SAMPLE_TEXTURE2D(t, s, p.xy).rgb * w.z;
            }
            half4 Frag(V i) : SV_Target
            {
                half3 w = pow(abs(i.facing), 4);
                w /= max(1e-4, w.x + w.y + w.z);
                half3 skin = Around(TEXTURE2D_ARGS(_Skin, sampler_Skin), i.rest.xyz / _SkinSize, w) * _Brighter;
                half3 cloth = Around(TEXTURE2D_ARGS(_Cloth, sampler_Cloth), i.rest.xyz / _ClothSize, w) * _Brighter;
                half isCloth = saturate(i.rest.w - 1), any = saturate(i.rest.w);
                InputData d = (InputData)0;
                d.positionWS = i.world;
                d.positionCS = i.position;
                d.normalWS = normalize(i.normal);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                d.shadowCoord = TransformWorldToShadowCoord(i.world);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.colour, 0).rgb * _BaseColor.rgb * lerp(1, lerp(skin, cloth, isCloth), any);
                s.specular = 0;
                s.smoothness = _Smoothness * lerp(1.5, lerp(1, .15, isCloth), any);       // eyes are the wettest
                s.occlusion = 1;
                s.alpha = 1;
                half4 c = UniversalFragmentPBR(d, s);
                // a lamp right above a head must not burn it white
                half top = max(c.r, max(c.g, c.b)), knee = .7;
                if (top > knee) c.rgb *= (knee + .3 * (1 - exp((knee - top) / .45))) / top;
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            float3 _LightDirection, _LightPosition;
            float4 Vert(In i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p = TransformObjectToWorld(i.position.xyz);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 light = normalize(_LightPosition - p);
                #else
                float3 light = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, TransformObjectToWorldNormal(i.normal), light)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(In i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.position.xyz); }
            half Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
