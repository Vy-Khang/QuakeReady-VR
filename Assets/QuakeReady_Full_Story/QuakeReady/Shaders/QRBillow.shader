// The body of an explosion: billows. About eighty round, lumpy masses come out of its middle one after another,
// roll over on themselves and cool down: white at first, then a dark crust with fire in its cracks, then smoke that is eaten away.
// They are painted flat in a few tones with hard edges and drawn solid (they hide one another).
// The technique follows "Small Magic" by @blendi (MIT licence); see QRMagic.hlsl.
// The mesh holds all the balls: POSITION = a point on a ball of radius 1, TEXCOORD0 / TEXCOORD1 = the numbers of that ball.
Shader "QuakeReady/Billow"
{
    Properties
    {
        _C ("Centre of the blast (world)", Vector) = (0, 0, 0, 0)
        _Ball ("Width of the fire, its height, its age, size of the blast (1 = big)", Vector) = (1, 1, 0, 1)
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest+10" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite On

        Pass
        {
            Name "Billow"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _C;
                float4 _Ball;
            CBUFFER_END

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
                float3 q : TEXCOORD2;
                float4 k : TEXCOORD3;
            };

            // the lumps of one ball at a place on it (the same in both stages, so its tones lie on its swellings)
            float lumps(float3 q, float seed) { return qrNoise3(q * 2.1 + seed * 31.0) * 0.62 + qrNoise3(q * 4.6 + seed * 17.0 + 4.0) * 0.38; }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float R = _Ball.x, H = _Ball.y, age = _Ball.z, kind = v.a.w, seed = v.b.z;
                // it comes out of the middle, a little after the one before it
                float forth = smoothstep(v.b.y, v.b.y + 0.4, age);
                float3 centre;
                if (kind < 0.5) centre = _C.xyz + float3(0.0, H, 0.0) + float3(v.a.x, v.a.y * 0.6, v.a.z) * R * 0.66 * forth;                   // the cap
                else if (kind < 1.5) centre = _C.xyz + float3(v.a.x * R * 0.13, H * v.b.w * forth, v.a.z * R * 0.13);                              // the stem
                else centre = _C.xyz + float3(v.a.x, 0.0, v.a.z) * (R * (0.5 + 0.62 * v.b.w) * forth + age * 1.6 * _Ball.w) + float3(0.0, (0.7 + v.b.w + age * 0.5) * _Ball.w + R * 0.06, 0.0);   // the skirt
                float rad = R * v.b.x * (0.3 + 0.7 * forth);
                // it turns over as it goes: its lumps climb its inner side, go over the top and down the outside
                float3 n = normalize(v.positionOS.xyz);
                float3 way = (kind > 0.5 && kind < 1.5) ? float3(cos(seed * 40.0), 0.0, sin(seed * 40.0)) : normalize(float3(v.a.x, 0.0, v.a.z) + float3(1e-3, 0.0, 0.0));
                float3 axis = float3(-way.z, 0.0, way.x);
                float ang = -age * (0.75 + 0.5 * frac(seed * 5.1));
                float3 q = n * cos(ang) + cross(axis, n) * sin(ang) + axis * dot(axis, n) * (1.0 - cos(ang));
                float3 w = centre + n * rad * (0.72 + 0.56 * lumps(q, seed));
                // how hot it still is: the cap longest, the skirt least
                float mine = max(age - v.b.y, 0.0);
                float heat = exp(-mine * (0.42 + 0.4 * frac(seed * 3.3)) * (kind > 1.5 ? 1.7 : (kind > 0.5 ? 1.25 : 1.0)));
                o.n = n;
                o.q = q;
                o.w = w;
                o.k = float4(heat, seed, kind, mine);
                o.positionCS = TransformWorldToHClip(w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float age = _Ball.z, heat = i.k.x, seed = i.k.y, kind = i.k.z, mine = i.k.w;
                float3 N = normalize(i.n);
                float3 eye = _WorldSpaceCameraPos.xyz;
                float lump = lumps(i.q, seed) + (qrNoise3(i.q * 9.5 + seed * 7.0) - 0.5) * 0.16;
                // what drifts up through the place: the smoke is eaten by it
                float drift = qrNoise3(i.w * 0.45 + float3(0.0, -age * 0.8, 0.0) + seed * 9.0) * 0.6 + qrNoise3(i.w * 1.25 + float3(0.0, -age * 1.3, 0.0)) * 0.4;
                float from = kind > 1.5 ? 1.3 : (kind > 0.5 ? 3.2 : 4.2), to = kind > 1.5 ? 3.6 : (kind > 0.5 ? 7.4 : 9.4);
                float gone = smoothstep(from, to, age + (seed - 0.5) * 1.6);
                if (drift * 0.75 + lump * 0.25 < gone * 1.08) discard;
                // the side that faces the heart of the blast is lit by it
                float inner = max(dot(N, normalize(float3(_C.x, _C.y + _Ball.y * 0.7, _C.z) - i.w)), 0.0);
                // white at first, all of it; then the swellings cool before the folds do: a dark crust with fire in its cracks
                float temp = heat * 1.2 + 0.7 * exp(-mine * 2.6) + 0.55 * inner * heat - (lump - 0.4) * 1.5 * (1.0 - 0.75 * heat) * step(0.0, lump - 0.4);
                temp += (0.4 - lump) * 0.9 * heat * step(0.0, 0.4 - lump);
                float w1 = qrNoise3(i.w * 0.8 + float3(0.0, -age * 0.35, 0.0) + seed * 5.0), w2 = qrNoise3(i.w * 2.1 + float3(0.0, -age * 0.5, 0.0) + seed * 3.0), w3 = qrNoise3(i.w * 5.0 + seed * 11.0);
                float eyeDist = distance(eye, i.w);
                float seen = 1.0 - smoothstep(22.0, 55.0, eyeDist);
                float crack = max(1.0 - smoothstep(0.012, 0.05, abs(w1 - 0.5)), 0.75 * (1.0 - smoothstep(0.02, 0.07, abs(w2 - 0.5)))) * seen;
                temp += crack * heat * 0.95 + ((w2 - 0.5) * 0.45 + (w3 - 0.5) * 0.25 * seen) * heat;
                // one that the eye is close to, or inside, is torn open there
                if (w2 * 0.65 + w3 * 0.35 > 0.1 + 0.98 * smoothstep(1.5, 10.0, eyeDist)) discard;
                float aa = fwidth(temp) * 1.2 + 0.006;
                float tone = 0.17 + 0.33 * smoothstep(0.52 - aa, 0.52 + aa, temp) + 0.36 * smoothstep(0.86 - aa, 0.86 + aa, temp);
                // smoke: black where it is thick, grey where the day reaches it, greyer as it thins
                float dayLit = smoothstep(0.5, 0.56, N.y * 0.5 + 0.3 * drift + 0.3 * lump + 0.1 + (w2 - 0.5) * 0.35 + (w3 - 0.5) * 0.2 * seen);
                float3 smoke = lerp(float3(0.06, 0.055, 0.06), lerp(float3(0.25, 0.235, 0.24), float3(0.46, 0.45, 0.47), gone), dayLit);
                smoke = lerp(smoke, float3(0.45, 0.1, 0.03), smoothstep(0.04, 0.1, heat) * smoothstep(0.4, 0.6, inner));
                float3 col = lerp(smoke, qrFireCol(tone), smoothstep(0.24 - aa, 0.24 + aa, temp));
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
