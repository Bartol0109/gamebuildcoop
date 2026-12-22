// Rain round the camera. Every drop looks up how high the roof or the ground is below it and ends there,
// so it stays dry inside; small rings show where drops land.
Shader "Restaurant/Rain"
{
    Properties { _Length ("Length of a streak", Float) = .42 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Length;
            CBUFFER_END
            TEXTURE2D(_RainGround);
            SAMPLER(sampler_RainGround);
            float4 _RainArea;
            float _Rain;
            half4 _RainColor;

            struct In { float3 place : POSITION; float4 corner : TEXCOORD0; };     // corner: u, v, ring, number
            struct V { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float2 look : TEXCOORD1; };     // look: ring, strength

            float Ground(float2 p) { return SAMPLE_TEXTURE2D_LOD(_RainGround, sampler_RainGround, (p - _RainArea.xy) * _RainArea.zw, 0).r; }

            V Vert(In i)
            {
                V o = (V)0;
                o.position = float4(0, 0, -10, 1);
                o.uv = i.corner.xy;
                if (i.corner.w > _Rain) return o;
                float3 eye = _WorldSpaceCameraPos, p;
                if (i.corner.z < .5)
                {
                    const float3 box = float3(22, 13, 22);
                    float3 fall = normalize(float3(.11, -1, .07));
                    p = i.place * box + fall * (_Time.y * (10 + i.corner.w * 3));
                    p = eye + (frac((p - eye) / box + .5) - .5) * box;
                    if (p.y - _Length < Ground(p.xz)) return o;
                    float3 to = p - eye;
                    float far = length(to);
                    float3 side = normalize(cross(to, fall)) * (max(.0035, far * .0008) * (i.corner.x - .5) * 2);
                    p += side - fall * (_Length * i.corner.y);
                    o.look = float2(0, .34 * saturate((far - .5) * 1.2) * saturate((11 - far) / 4));
                }
                else
                {
                    const float2 box = 17;
                    float clock = _Time.y * 2.3 + i.place.y * 17, life = frac(clock), turn = floor(clock);
                    float2 at = i.place.xz * box + frac(turn * float2(.7548, .5698)) * box;
                    at = eye.xz + (frac((at - eye.xz) / box + .5) - .5) * box;
                    float size = .02 + life * .075;
                    p = float3(at.x, Ground(at) + .018, at.y);
                    p.xz += (i.corner.xy - .5) * 2 * size;
                    o.look = float2(1, (1 - life) * .5 * saturate((8.5 - length(at - eye.xz)) / 3));
                }
                o.position = TransformWorldToHClip(p);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float a = i.look.y;
                if (i.look.x > .5) { float r = length(i.uv - .5) * 2; a *= smoothstep(.62, .75, r) * smoothstep(1, .88, r); }
                else a *= smoothstep(0, .25, i.uv.y) * (1 - i.uv.y * .65);
                return half4(_RainColor.rgb, a);
            }
            ENDHLSL
        }
    }
}
