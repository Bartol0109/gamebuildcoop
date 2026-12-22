// Grass, leaves and curtains in the wind. How far a point moves depends on its height only: nothing at From, all of it at To
// (From may be above To, for things that hang).
Shader "Restaurant/Sway"
{
    Properties
    {
        _BaseColor ("Color", Color) = (.4, .7, .3, 1)
        _From ("Still at this height", Float) = 0
        _To ("Moves most at this height", Float) = 1
        _Strength ("How far, in metres", Float) = .05
        _Speed ("Speed", Float) = 1
        [Toggle] _Up ("Lit like the ground", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        float _From, _To, _Strength, _Speed, _Up, _Cull;
        CBUFFER_END

        float3 Wind(float3 p)
        {
            float w = saturate((p.y - _From) / (_To - _From));
            float t = _Time.y * _Speed;
            // long gusts travel over everything, the small shiver is different for every leaf
            float gust = sin(t * 1.1 - dot(p.xz, float2(.42, .3))) * .6 + sin(t * .47 - dot(p.xz, float2(.11, -.17))) * .4 + .25;
            float2 shiver = float2(sin(t * 4.3 + dot(p, float3(5.1, 3.7, 2.3))), cos(t * 3.7 + dot(p, float3(2.9, 4.1, 5.7))));
            p.xz += (float2(.8, .6) * gust + shiver * .22) * (w * w * _Strength);
            return p;
        }
        struct In { float4 position : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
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
            struct V { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half fog : TEXCOORD2; };
            V Vert(In i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                o.world = Wind(TransformObjectToWorld(i.position.xyz));
                o.position = TransformWorldToHClip(o.world);
                o.normal = lerp(TransformObjectToWorldNormal(i.normal), float3(0, 1, 0), _Up);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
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
                // blades are darker where they come out of the ground
                s.albedo = _BaseColor.rgb * lerp(1, lerp(.78, 1.08, saturate((i.world.y - _From) / (_To - _From))), _Up);
                s.occlusion = 1;
                s.alpha = 1;
                half4 c = UniversalFragmentPBR(d, s);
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
                float3 p = Wind(TransformObjectToWorld(i.position.xyz));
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
            float4 Vert(In i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformWorldToHClip(Wind(TransformObjectToWorld(i.position.xyz))); }
            half Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
