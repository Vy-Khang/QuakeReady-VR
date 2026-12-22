// Flames with a body. Each flame is a round tube (full low down, drawn in to a point) that is moved by this shader:
// swellings climb it, its middle line snakes, its top closes at a neck, comes away, rises and dwindles; then it stands up again,
// never the same height twice. It is painted flat in three tones by which way its skin faces (pale at its heart, red at its rim)
// and it is drawn solid, so flames hide one another and are hidden by walls.
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
// The mesh holds a group of flames: POSITION = (cos, height 0-1, sin), TEXCOORD0 = (number of its own, height, thickness, 0),
// TEXCOORD1 = where the flame stands in the group. The object's scale: x = how wide the group is, y = how tall the flames are.
Shader "QuakeReady/Tongue"
{
    Properties
    {
        _Glow ("Brightness", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest+12" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite On

        Pass
        {
            Name "Tongue"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Glow;
            CBUFFER_END

            // set for every fire at once (Shader.SetGlobalVector): a whirlwind (x, z, radius, strength) and a black hole (x, y, z, strength)
            float4 _QRTwist;
            float4 _QRHole;

            #include "QRMagic.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 a : TEXCOORD0;
                float4 b : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 w : TEXCOORD0;
                float3 n : TEXCOORD1;
                float3 k : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float now = _Time.y;
                float3 origin = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float sx = length(float3(UNITY_MATRIX_M[0][0], UNITY_MATRIX_M[1][0], UNITY_MATRIX_M[2][0]));
                float sy = length(float3(UNITY_MATRIX_M[0][1], UNITY_MATRIX_M[1][1], UNITY_MATRIX_M[2][1]));
                float3 foot = origin + float3(v.b.x * sx, v.b.y * sy, v.b.z * sx);
                float seed = v.a.x + frac(dot(origin.xz, float2(0.618, 0.414))) * 7.0;
                float h = v.positionOS.y;
                // each time it stands up: how long that lasts, how far through it is, and two numbers of its own
                float T = 0.75 + 0.85 * frac(seed * 7.13), tt = now / T + seed * 13.7, ph = frac(tt);
                float r1 = qrHash(float2(floor(tt), seed * 91.0)), r2 = qrHash(float2(seed * 17.0, floor(tt) + 3.0));
                float H = sy * v.a.y * (0.45 + 0.75 * r1);
                float grow = smoothstep(0.0, 0.25, ph) * (1.0 - smoothstep(0.82, 1.0, ph));
                // the neck that parts its top from it
                float neck = 0.5 + 0.2 * r2, parted = smoothstep(0.5, 0.72, ph), above = smoothstep(neck - 0.04, neck + 0.04, h);
                // its girth: full low down, drawn in to a point, with swellings that climb it
                float girth = (0.62 + 0.38 * smoothstep(0.0, 0.2, h)) * pow(max(1.0 - h, 0.0), 0.9);
                girth *= 1.0 + 0.32 * h * sin(h * 8.0 - now * (6.0 + 3.0 * r1) + seed * 9.0);
                float nk = (h - neck) / 0.11;
                girth *= 1.0 - parted * exp(-nk * nk);
                girth *= lerp(1.0, 1.0 - smoothstep(0.68, 1.0, ph), above);
                float R = v.a.z * sx * (0.8 + 0.35 * H) * girth * sqrt(grow);
                float y = (h * grow + above * parted * (ph - 0.5) * 0.8) * H;
                // its middle line snakes, in bends that climb it
                float up = pow(max(h, 0.0), 1.4) * H;
                float2 bend = (float2(qrNoise(float2(seed * 40.0, h * 2.2 - now * 2.4)), qrNoise(float2(seed * 23.0 + 9.0, h * 2.2 - now * 2.4))) - 0.5) * 0.9 * up;
                float3 w = foot + float3(bend.x, y, bend.y);
                // a whirlwind drags it round and in, a black hole draws it up and over toward itself
                if (_QRTwist.w > 0.0)
                {
                    float2 tv = foot.xz - _QRTwist.xy;
                    float tl = length(tv);
                    w.xz += (float2(-tv.y, tv.x) * 0.7 - tv * 0.7) / max(tl, 0.1) * _QRTwist.w * up * (1.0 - smoothstep(3.0, _QRTwist.z * 1.4, tl));
                }
                if (_QRHole.w > 0.0)
                {
                    float3 th = _QRHole.xyz - foot;
                    float hl = length(th);
                    w += (th / max(hl, 0.1)) * _QRHole.w * up * 1.4 * (1.0 - smoothstep(8.0, 34.0, hl));
                }
                w.xz += v.positionOS.xz * R;
                o.n = normalize(float3(v.positionOS.x, 0.4 + 0.5 * h, v.positionOS.z));
                o.w = w;
                o.k = float3(seed, above * parted, h);
                o.positionCS = TransformWorldToHClip(w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float now = _Time.y, h = i.k.z;
                // what climbs through it eats the top ragged and carries the tones up with it
                float eat = qrNoise3(float3(i.w.x * 6.0 + 3.0, i.w.y * 4.5 - now * 6.0, i.w.z * 6.0));
                if (eat * smoothstep(0.5, 1.0, h) > 0.58) discard;
                float3 toEye = _WorldSpaceCameraPos.xyz - i.w;
                // one that stands right at the eye is not drawn: it is walked through
                if (dot(toEye, toEye) < 0.5) discard;
                float flow = qrNoise3(float3(i.w.x * 4.0, i.w.y * 3.2 - now * 4.2, i.w.z * 4.0));
                float facing = abs(dot(normalize(i.n), normalize(toEye)));
                // hot where it is looked into and low down; what has come away from it is redder
                float hot = clamp(pow(facing, 1.25) * 1.35 * (1.0 - 0.8 * pow(max(h, 0.0), 0.85)) + (flow - 0.5) * 0.45 - 0.3 * i.k.y, 0.0, 1.0);
                // three tones, laid flat as paint is
                float aa = fwidth(hot) * 1.2 + 0.008;
                float tone = 0.17 + 0.33 * smoothstep(0.32 - aa, 0.32 + aa, hot) + 0.36 * smoothstep(0.62 - aa, 0.62 + aa, hot);
                return half4(qrFireCol(tone) * _Glow, 1.0);
            }
            ENDHLSL
        }
    }
}
