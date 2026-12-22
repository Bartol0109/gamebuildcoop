// A simple sky: two colours, the sun or the moon, stars, and flat paper clouds that drift with the wind.
Shader "Restaurant/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (.33, .68, .92, 1)
        _Horizon ("Horizon", Color) = (.62, .85, .94, 1)
        _Glow ("Sun and moon", Color) = (1, .95, .85, 1)
        _Cloud ("Clouds", Color) = (1, 1, 1, 1)
        _Body ("Direction, w = day", Vector) = (0, 1, 0, 1)
        _Clear ("Sun can be seen", Float) = 1
        _Cover ("Covered", Float) = .15
        _Stars ("Stars", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Top, _Horizon, _Glow, _Cloud;
            float4 _Body;
            float _Clear, _Cover, _Stars;
            CBUFFER_END
            struct V { float4 position : SV_POSITION; float3 way : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.position = TransformObjectToHClip(p.xyz); o.way = p.xyz; return o; }

            float Hash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float3 Hash3(float3 p) { p = frac(p * float3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Puffs(float2 p) { return Noise(p) * .58 + Noise(p * 2.2 + 7) * .28 + Noise(p * 4.7 + 3) * .14; }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.way);
                half3 c = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(d.y * 1.5), .62));
                float near = dot(d, normalize(_Body.xyz));

                // stars
                float3 q = d * 60, cell = floor(q), h = Hash3(cell);
                float star = step(.955, h.x) * smoothstep(.16, .04, length(q - cell - .5 - (h - .5) * .5)) * (.55 + .45 * sin(_Time.y * (1 + h.y * 2) + h.z * 40));
                c += star * _Stars * _Clear * smoothstep(.02, .2, d.y) * half3(.9, .95, 1);

                // the sun with a warm haze; the moon with a bite out of it
                float day = _Body.w;
                c += _Glow.rgb * _Clear * (pow(saturate(near), 14) * .16 + pow(saturate(near), 90) * .22) * lerp(.35, 1, day);
                float disc = smoothstep(.99885, .9990, near) * day;
                float3 side = normalize(cross(float3(0, 1, 0), _Body.xyz));
                float shade = dot(d, normalize(_Body.xyz + side * .022 + float3(0, .012, 0)));
                disc += smoothstep(.99935, .9995, near) * smoothstep(.9995, .99935, shade) * (1 - day);
                c = lerp(c, lerp(half3(.93, .96, 1), half3(1, .97, .86), day), disc * _Clear);

                // clouds in two flat tones
                float2 uv = d.xz / (max(d.y, 0) + .16) * 1.15 + _Time.y * float2(.009, .004);
                float n = Puffs(uv), edge = lerp(.66, .2, _Cover), soft = .018 + .05 * _Cover;
                float cloud = smoothstep(edge, edge + soft, n) * smoothstep(.015, .13, d.y);
                half3 tone = _Cloud.rgb * lerp(1, .88, smoothstep(edge + .07, edge + .07 + soft, n));
                c = lerp(c, tone, cloud * .92);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
