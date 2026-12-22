// The sea: waves that really go up and down, smooth, with ripples, the sky and the sun on them, water that runs up the sand and back, and foam where it is shallow.
// The mesh says in its first coordinates how far a point is from the beach, and how high the ground is under it.
Shader "Restaurant/Sea"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (.36, .8, .8, 1)
        _Deep ("Deep", Color) = (.1, .5, .62, 1)
        _Foam ("Foam", Color) = (.95, .99, .98, 1)
        _Sand ("Wet sand", Color) = (.8, .67, .45, 1)
        _Height ("Waves, in metres", Float) = .16
        _Run ("Rise and fall at the beach", Float) = .04
        _Speed ("Speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Shallow, _Deep, _Foam, _Sand;
            float _Height, _Run, _Speed;
            CBUFFER_END

            struct In { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 position : SV_POSITION; float3 world : TEXCOORD0; float4 shore : TEXCOORD1; };     // away, ground, crest, fog

            float _Rain, _Swell;       // Weather.cs
            float _SeaShift;           // SeaSurface.cs

            float Hash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            V Vert(In i)
            {
                V o;
                float3 p = TransformObjectToWorld(i.position.xyz);
                float t = (_Time.y + _SeaShift) * _Speed, open = smoothstep(1, 11, i.uv.x);
                float big = sin(dot(p.xz, float2(.31, .22)) + t * 1.05) * .45 + sin(dot(p.xz, float2(-.19, .47)) + t * 1.35) * .3,
                      small = sin(dot(p.xz, float2(.83, -.61)) + t * 1.9) * .15 + sin(dot(p.xz, float2(1.3, 1.1)) - t * 2.4) * .1;
                float crest = big + small, wave = big * (1 + _Swell) + small * (1 + _Swell * .35);       // the same in SeaSurface.cs
                // at the beach all of it comes and goes, not everywhere at the same moment
                float run = sin(t * .85 + sin(p.x * .13) * 1.5 + sin(p.z * .11) * 1.5);
                p.y += wave * _Height * lerp(.1, 1, open) + run * _Run * (1 - open);
                p.xz += float2(sin(p.z * .7 + t * 1.1), cos(p.x * .6 + t)) * .12 * open;
                o.world = p;
                o.position = TransformWorldToHClip(p);
                o.shore = float4(i.uv, crest * open, ComputeFogFactor(o.position.z));
                return o;
            }

            // ---- the surface, worked out for every pixel, so that the triangles of the mesh don't show.
            // The four big waves are the same as in Vert (SeaSurface.cs counts on those), the small ones are only light.
            void Add(inout float2 slope, float2 p, float2 k, float speed, float height) { slope += k * (cos(dot(p, k) + speed) * height); }

            // slope of smooth noise
            float2 Bumps(float2 p)
            {
                const float e = .08;
                float h = Noise(p);
                return float2(Noise(p + float2(e, 0)) - h, Noise(p + float2(0, e)) - h) / e;
            }

            // 'pixel' is how many metres one pixel covers: what is finer than that would only flicker
            float2 Slope(float2 p, float t, float open, float pixel)
            {
                float2 s = 0;
                float big = 1 + _Swell, small = 1 + _Swell * .35;
                Add(s, p, float2(.31, .22), t * 1.05, .45 * big);
                Add(s, p, float2(-.19, .47), t * 1.35, .3 * big);
                Add(s, p, float2(.83, -.61), t * 1.9, .15 * small);
                Add(s, p, float2(1.3, 1.1), -t * 2.4, .1 * small);
                s *= _Height * lerp(.1, 1, open);
                float calm = lerp(.45, 1, open), wind = .7 + .6 * Noise(p * .07 + t * .05);
                float2 bent = p + (float2(Noise(p * .31), Noise(p.yx * .31 + 7)) - .5) * 2.4;
                float2 mid = 0;
                Add(mid, bent, float2(2.1, 1.2), t * 2.3, .022);
                Add(mid, bent, float2(-1.1, 2.9), t * 2.7, .016);
                Add(mid, bent, float2(3.6, -2.4), t * 3.3, .01);
                s += mid * calm * wind * saturate(1.3 - pixel * 1.6);
                s += Bumps(p * 1.7 + float2(t * .5, t * .32)) * .055 * calm * wind * saturate(1.3 - pixel * 1.7);
                s += Bumps(p * 4.3 - float2(t * .62, -t * .45)) * .04 * calm * wind * saturate(1.3 - pixel * 4);
                s += Bumps(p * 10 + float2(-t * .9, t * 1.1)) * .022 * (1 + _Rain * 1.5) * saturate(1.3 - pixel * 10);
                return s;
            }

            // thin threads of foam, like a net that drifts apart
            float Lace(float2 p, float t)
            {
                p += (float2(Noise(p * 1.3 + t * .2), Noise(p.yx * 1.3 - t * .17)) - .5) * .9;
                float a = abs(Noise(p * 1.9 + t * .12) - .5), b = abs(Noise(p * 3.7 - t * .1) - .5);
                return saturate(1 - min(a, b * 1.4) * 9);
            }

            half4 Frag(V i) : SV_Target
            {
                float t = (_Time.y + _SeaShift) * _Speed, away = i.shore.x, depth = i.world.y - i.shore.y, open = smoothstep(1, 11, away);
                float2 p = i.world.xz;
                float pixel = max(length(ddx(p)), length(ddy(p)));
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float2 slope = Slope(p, t, open, pixel);
                float3 n = normalize(float3(-slope.x, 1, -slope.y));

                // ---- the water itself: sand shining through at the beach, then turquoise, then deep; brighter and darker patches
                float patches = Noise(p * .055 + t * .01) * .65 + Noise(p * .16 - t * .015) * .35;
                half3 c = lerp(_Shallow.rgb, _Deep.rgb, smoothstep(1.5, 24, away + (patches - .5) * 9 * open));
                c = lerp(c, _Deep.rgb * .72, smoothstep(22, 90, away) * .75);
                c *= .93 + patches * .14;
                // the net of light on the sand
                float2 q = p * 1.15 + slope * 2;
                float net = pow(saturate(1 - abs(Noise(q + t * .35) - Noise(q * 1.1 + 5 - t * .3)) * 3.2), 5);
                c = lerp(_Sand.rgb * (1 + net * .22), c, saturate(.22 + depth * 2.6));
                c += c * net * .16 * smoothstep(1.6, .3, depth) * saturate(1.3 - pixel * 3);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 light = sun.color * sun.shadowAttenuation;
                half3 color = c * (SampleSH(float3(0, 1, 0)) + light * saturate(dot(n, sun.direction)));
                // light coming through the crests that stand against the sun
                color += _Shallow.rgb * light * (pow(saturate(dot(-view, sun.direction)), 3) * saturate(i.shore.z) * .18);

                // ---- the sky in it, at any hour: the haze at the horizon, bluer higher up
                float3 m = reflect(-view, n);
                m.y = abs(m.y);
                half3 sky = lerp(unity_FogColor.rgb, max(SampleSH(float3(0, 1, 0)), unity_FogColor.rgb * .55), saturate(m.y * 1.6) * .7);
                half fresnel = .02 + .98 * pow(1 - saturate(dot(n, view)), 5);
                color = lerp(color, sky, saturate(fresnel) * .62);

                // ---- the sun: a soft path, and sparks on it
                float3 h = normalize(sun.direction + view);
                float gleam = saturate(dot(n, h));
                color += light * (pow(gleam, 90) * .16 + smoothstep(.45, 1, pow(gleam, 700)) * .85);

                // ---- foam: along the sand, on the waves that roll in, and a little on the highest crests
                float rough = Noise(p * 2.1 + t * .15) * .6 + Noise(p * 5.3 - t * .2) * .4, lace = Lace(p, t);
                float foam = smoothstep(0, .02, .022 + rough * .045 - depth);
                foam = max(foam, smoothstep(.2, .04, depth) * lace * .7);
                float roll = frac(away / 4.5 + t * .11 + Noise(p * .18) * .55), near = smoothstep(1.2, 2.2, away) * smoothstep(12, 6, away);
                foam = max(foam, smoothstep(0, .035, roll - .945 + (rough - .5) * .09) * smoothstep(.85, .6, rough) * near);
                foam = max(foam, smoothstep(.62, .95, roll) * lace * near * .45);      // what a wave leaves behind
                foam = max(foam, smoothstep(0, .2, i.shore.z - .72 + min(_Swell, 2) * .17 + (rough - .5) * .5) * lace * .7 * saturate(1.3 - pixel * 2));
                color = lerp(color, _Foam.rgb * (SampleSH(float3(0, 1, 0)) + light * .65), foam * .9);
                return half4(MixFog(color, i.shore.w), 1);
            }
            ENDHLSL
        }
    }
}
